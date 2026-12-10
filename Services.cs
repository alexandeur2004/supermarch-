using System.Globalization;
using System.Security.Cryptography;

// ============================================================
//  SÉCURITÉ : les codes PIN ne sont pas stockés en clair
// ============================================================
static class Securite
{
    public static string NouveauSel() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

    public static string Hasher(string pin, string sel) =>
        Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(
            pin, Convert.FromBase64String(sel), 100_000, HashAlgorithmName.SHA256, 32));

    public static void Definir(Employe e, string pin)
    {
        e.Sel = NouveauSel();
        e.PinHash = Hasher(pin, e.Sel);
    }

    public static bool Verifier(Employe e, string pin) => e.PinHash == Hasher(pin, e.Sel);
}

// ============================================================
//  DONNÉES EN MÉMOIRE : aucune base de données, aucun fichier.
//  Tout est stocké dans des List<T> (voir la classe Donnees dans Models.cs).
//  Les données sont perdues à la fermeture du programme.
// ============================================================
static class Magasin
{
    public static Donnees D { get; } = new();

    public static void Initialiser()
    {
        if (D.Employes.Any()) return;

        var admin = new Employe { Id = D.NouvelId(), Nom = "Admin", Role = Role.Manager };
        Securite.Definir(admin, "1234");
        var caisse = new Employe { Id = D.NouvelId(), Nom = "Caissier 1", Role = Role.Caissier };
        Securite.Definir(caisse, "0000");
        D.Employes.AddRange(new[] { admin, caisse });

        int f1 = D.NouvelId(), f2 = D.NouvelId();
        D.Fournisseurs.Add(new Fournisseur { Id = f1, Nom = "AgriFrance", Telephone = "0102030405" });
        D.Fournisseurs.Add(new Fournisseur { Id = f2, Nom = "BoissonsPlus", Telephone = "0605040302" });

        void P(string code, string nom, string cat, decimal prix, decimal achat, int stock, decimal tva, int jours, int f) =>
            D.Produits.Add(new Produit
            {
                Id = D.NouvelId(), CodeBarres = code, Nom = nom, Categorie = cat, Prix = prix, PrixAchat = achat,
                Stock = stock, TauxTva = tva, FournisseurId = f,
                DatePeremption = jours > 0 ? DateTime.Today.AddDays(jours) : null
            });

        P("", "Lait demi-écrémé 1L", "Crèmerie", 1.15m, 0.70m, 60, 0.055m, 20, f1);
        P("", "Baguette tradition", "Boulangerie", 1.10m, 0.45m, 40, 0.055m, 2, f1);
        P("", "Pommes (kg)", "Fruits", 2.99m, 1.60m, 80, 0.055m, 10, f1);
        P("", "Yaourt nature x4", "Crèmerie", 1.65m, 0.90m, 8, 0.055m, 15, f1);
        P("", "Eau minérale 6x1,5L", "Boissons", 3.20m, 1.80m, 100, 0.055m, 0, f2);
        P("5449000000996", "Coca-Cola 33cl", "Boissons", 1.20m, 0.65m, 70, 0.055m, 0, f2);
        P("3017620422003", "Nutella 400g", "Épicerie sucrée", 4.20m, 2.90m, 35, 0.055m, 0, f1);
        P("", "Vin rouge 75cl", "Boissons", 6.90m, 3.80m, 30, 0.20m, 0, f2);
        P("", "Liquide vaisselle", "Entretien", 2.50m, 1.10m, 5, 0.20m, 0, f1);
    }
}

// ============================================================
//  OUTILS D'ENTRÉE / AFFICHAGE
// ============================================================
static class Io
{
    public static readonly CultureInfo Fr = new("fr-FR");

    public static string Lire(string label)
    {
        Console.Write($"{label} : ");
        return Console.ReadLine()?.Trim() ?? "";
    }

    public static int LireInt(string label, int min = int.MinValue, int max = int.MaxValue)
    {
        while (true)
        {
            if (int.TryParse(Lire(label), out var v) && v >= min && v <= max) return v;
            Console.WriteLine("  Valeur invalide, réessayez.");
        }
    }

    public static decimal LireDecimal(string label, decimal min = 0)
    {
        while (true)
        {
            var s = Lire(label).Replace('.', ',');
            if (decimal.TryParse(s, NumberStyles.Number, Fr, out var v) && v >= min) return v;
            Console.WriteLine("  Montant invalide, réessayez.");
        }
    }

    public static DateTime? LireDateOptionnelle(string label)
    {
        var s = Lire(label);
        return DateTime.TryParse(s, Fr, DateTimeStyles.None, out var dt) ? dt : null;
    }

    public static bool Confirmer(string question)
    {
        var r = Lire($"{question} (o/n)").ToLower();
        return r is "o" or "oui";
    }

    public static void Pause()
    {
        Console.WriteLine("\nAppuyez sur Entrée pour continuer...");
        Console.ReadLine();
    }

    public static void Titre(string titre)
    {
        Console.Clear();
        Console.WriteLine(new string('=', 60));
        Console.WriteLine($"  {titre}");
        Console.WriteLine(new string('=', 60));
    }

    public static string Tronq(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
    public static string Eur(decimal m) => m.ToString("C", Fr);
}
