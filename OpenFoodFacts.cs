using System.Net;
using System.Text.Json;

// Informations récupérées sur Open Food Facts pour un code-barres
record InfoProduit(
    string Code,
    string Nom,
    string Marque,
    string Conditionnement,
    List<string> Categories,
    string NutriScore,
    List<string> Allergenes);

/// <summary>
/// Client minimal de l'API Open Food Facts (gratuite, sans clé).
/// Documentation : https://openfoodfacts.github.io/openfoodfacts-server/api/
/// </summary>
static class OpenFoodFacts
{
    static readonly HttpClient Http = CreerClient();
    static readonly Dictionary<string, InfoProduit?> Cache = new();

    static HttpClient CreerClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        // Open Food Facts demande un User-Agent identifiant l'application
        c.DefaultRequestHeaders.UserAgent.ParseAdd("SupermarcheConsole/2.0 (projet-scolaire)");
        return c;
    }

    /// <summary>Vérifie la clé de contrôle d'un code EAN-8, UPC-A (12), EAN-13 ou GTIN-14.</summary>
    public static bool EanValide(string code)
    {
        if (code.Length is not (8 or 12 or 13 or 14) || !code.All(char.IsDigit)) return false;
        int somme = 0;
        for (int i = 0; i < code.Length - 1; i++)
        {
            int chiffre = code[code.Length - 2 - i] - '0';
            somme += chiffre * (i % 2 == 0 ? 3 : 1);
        }
        return (10 - somme % 10) % 10 == code[^1] - '0';
    }

    /// <summary>
    /// Retourne (info, null) si trouvé ; (null, null) si absent de la base ;
    /// (null, message) en cas d'erreur réseau.
    /// </summary>
    public static (InfoProduit? Info, string? Erreur) Rechercher(string code)
    {
        if (Cache.TryGetValue(code, out var enCache)) return (enCache, null);

        var url = $"https://world.openfoodfacts.org/api/v2/product/{code}.json" +
                  "?fields=product_name,product_name_fr,brands,quantity,categories,nutriscore_grade,allergens_tags&lc=fr";
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            using var resp = Http.Send(req);

            if (resp.StatusCode == HttpStatusCode.NotFound) { Cache[code] = null; return (null, null); }
            if (!resp.IsSuccessStatusCode) return (null, $"Open Food Facts a répondu {(int)resp.StatusCode}.");

            using var flux = resp.Content.ReadAsStream();
            using var doc = JsonDocument.Parse(flux);
            var racine = doc.RootElement;

            bool trouve = racine.TryGetProperty("status", out var st) && st.ValueKind == JsonValueKind.Number && st.GetInt32() == 1;
            if (!trouve || !racine.TryGetProperty("product", out var p)) { Cache[code] = null; return (null, null); }

            var nom = Texte(p, "product_name_fr");
            if (nom == "") nom = Texte(p, "product_name");

            var categories = Texte(p, "categories")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

            var nutri = Texte(p, "nutriscore_grade").ToUpperInvariant();
            if (nutri.Length != 1 || nutri[0] < 'A' || nutri[0] > 'E') nutri = "";

            var allergenes = new List<string>();
            if (p.TryGetProperty("allergens_tags", out var tags) && tags.ValueKind == JsonValueKind.Array)
                foreach (var t in tags.EnumerateArray())
                {
                    var s = t.GetString() ?? "";
                    var i = s.IndexOf(':');
                    if (i >= 0) s = s[(i + 1)..];
                    if (s != "") allergenes.Add(s);
                }

            var info = new InfoProduit(code, nom, Texte(p, "brands").Split(',')[0].Trim(),
                Texte(p, "quantity"), categories, nutri, allergenes);
            Cache[code] = info;
            return (info, null);
        }
        catch (TaskCanceledException) { return (null, "Délai dépassé : Open Food Facts ne répond pas."); }
        catch (HttpRequestException) { return (null, "Pas de connexion à Internet ou service indisponible."); }
        catch (JsonException) { return (null, "Réponse illisible de la part d'Open Food Facts."); }
    }

    static string Texte(JsonElement el, string nom) =>
        el.TryGetProperty(nom, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
