partial class Program
{
    // Traduction des 14 allergènes réglementaires (tags Open Food Facts → français)
    static readonly Dictionary<string, string> AllergenesFr = new()
    {
        ["milk"] = "lait", ["gluten"] = "gluten", ["eggs"] = "œufs", ["peanuts"] = "arachides",
        ["soybeans"] = "soja", ["nuts"] = "fruits à coque", ["fish"] = "poisson",
        ["crustaceans"] = "crustacés", ["celery"] = "céleri", ["mustard"] = "moutarde",
        ["sesame-seeds"] = "sésame", ["sulphur-dioxide-and-sulphites"] = "sulfites",
        ["lupin"] = "lupin", ["molluscs"] = "mollusques"
    };

    static string NomAllergene(string tag) => AllergenesFr.TryGetValue(tag, out var fr) ? fr : tag;

    // ============================================================
    //  AFFICHAGE
    // ============================================================
    static void AfficherProduits(IEnumerable<Produit> produits)
    {
        Console.WriteLine($"\n{"ID",4} {"Nom",-22} {"Catégorie",-12} {"Prix",9} {"Stock",5} {"Nutri",5}  Péremption");
        Console.WriteLine(new string('-', 76));
        foreach (var p in produits)
        {
            var per = p.DatePeremption?.ToString("dd/MM/yyyy") ?? "-";
            var alerte = p.Stock <= p.SeuilAlerte ? " ⚠" : "";
            var nutri = p.NutriScore == "" ? "-" : p.NutriScore;
            Console.WriteLine($"{p.Id,4} {Io.Tronq(p.Nom, 22),-22} {Io.Tronq(p.Categorie, 12),-12} {Io.Eur(p.Prix),9} {p.Stock,5} {nutri,5}  {per}{alerte}");
        }
    }

    static void FicheProduit(Produit p)
    {
        Console.WriteLine($"\n{p.Nom}" + (p.Marque != "" ? $" — {p.Marque}" : "") +
                          (p.Conditionnement != "" ? $" ({p.Conditionnement})" : ""));
        Console.WriteLine($"ID {p.Id} | Code-barres : {(p.CodeBarres == "" ? "aucun" : p.CodeBarres)} | Catégorie : {p.Categorie}");
        Console.WriteLine($"Prix TTC : {Io.Eur(p.Prix)} | Prix d'achat HT : {(p.PrixAchat > 0 ? Io.Eur(p.PrixAchat) : "inconnu")} | TVA : {p.TauxTva:P1}");
        Console.WriteLine($"Stock : {p.Stock} (alerte à {p.SeuilAlerte}) | Péremption : {p.DatePeremption?.ToString("dd/MM/yyyy") ?? "-"}");
        if (!p.DonneesOff)
        {
            Console.WriteLine("Données nutritionnelles : non renseignées (aucune donnée Open Food Facts).");
            return;
        }
        Console.WriteLine($"Nutri-Score : {(p.NutriScore == "" ? "non disponible" : p.NutriScore)}");
        Console.WriteLine($"Allergènes déclarés : {(p.Allergenes.Any() ? string.Join(", ", p.Allergenes.Select(NomAllergene)) : "aucun")}");
        Console.WriteLine("Source : Open Food Facts — à vérifier sur l'emballage.");
    }

    // ============================================================
    //  RECHERCHE
    // ============================================================
    static Produit? TrouverProduit(string saisie)
    {
        if (saisie.Length >= 8 && saisie.All(char.IsDigit))
            return D.Produits.FirstOrDefault(p => p.CodeBarres == saisie);
        if (int.TryParse(saisie, out var id))
            return D.Produits.FirstOrDefault(p => p.Id == id);

        var res = D.Produits.Where(p => p.Nom.Contains(saisie, StringComparison.OrdinalIgnoreCase)).ToList();
        if (res.Count == 1) return res[0];
        if (res.Count > 1)
        {
            Console.WriteLine("Plusieurs résultats :");
            AfficherProduits(res);
            return D.Produits.FirstOrDefault(p => p.Id == Io.LireInt("ID du produit voulu"));
        }
        return null;
    }

    // ============================================================
    //  MENU PRODUITS
    // ============================================================
    static void MenuProduits()
    {
        while (true)
        {
            Io.Titre("PRODUITS");
            Console.WriteLine(" 1. Lister");
            Console.WriteLine(" 2. Rechercher (code-barres, ID ou nom) et voir la fiche");
            Console.WriteLine(" 3. Ajouter un produit (scan du code-barres)   [manager]");
            Console.WriteLine(" 4. Modifier                                   [manager]");
            Console.WriteLine(" 5. Supprimer                                  [manager]");
            Console.WriteLine(" 6. Actualiser les infos depuis Open Food Facts [manager]");
            Console.WriteLine(" 7. Produits sans un allergène donné");
            Console.WriteLine(" 0. Retour");
            switch (Io.LireInt("\nChoix", 0, 7))
            {
                case 1: AfficherProduits(D.Produits.OrderBy(p => p.Categorie).ThenBy(p => p.Nom)); Io.Pause(); break;
                case 2:
                    var p = TrouverProduit(Io.Lire("Code-barres, ID ou nom"));
                    if (p == null) Console.WriteLine("Introuvable."); else FicheProduit(p);
                    Io.Pause(); break;
                case 3: if (ExigerManager()) AjouterProduit(); break;
                case 4: if (ExigerManager()) ModifierProduit(); break;
                case 5: if (ExigerManager()) SupprimerProduit(); break;
                case 6: if (ExigerManager()) ActualiserDepuisOff(); break;
                case 7: RechercheSansAllergene(); break;
                case 0: return;
            }
        }
    }

    // ============================================================
    //  AJOUT / IMPORT
    // ============================================================
    static void AjouterProduit()
    {
        var code = Io.Lire("Code-barres (Entrée = produit sans code, ex. fruits au poids)");
        if (code != "") { ImporterProduit(code); Io.Pause(); return; }

        var p = new Produit { Id = D.NouvelId() };
        while (p.Nom == "") p.Nom = Io.Lire("Nom");
        p.Marque = Io.Lire("Marque (facultatif)");
        p.Categorie = Io.Lire("Catégorie");
        SaisirDetails(p);
        D.Produits.Add(p);
        Console.WriteLine("Produit ajouté.");
        Io.Pause();
    }

    /// <summary>Crée un produit à partir d'un code-barres, pré-rempli via Open Food Facts si possible.</summary>
    static Produit? ImporterProduit(string code)
    {
        if (!OpenFoodFacts.EanValide(code))
        {
            Console.WriteLine("Code-barres invalide (longueur ou clé de contrôle incorrecte).");
            return null;
        }
        var existant = D.Produits.FirstOrDefault(x => x.CodeBarres == code);
        if (existant != null)
        {
            Console.WriteLine($"Déjà au catalogue : {existant.Nom} (ID {existant.Id}).");
            return existant;
        }

        Console.WriteLine("Recherche sur Open Food Facts...");
        var (info, erreur) = OpenFoodFacts.Rechercher(code);
        var p = new Produit { Id = D.NouvelId(), CodeBarres = code };

        if (info == null)
        {
            Console.WriteLine(erreur != null ? $"⚠ {erreur}" : "Produit absent d'Open Food Facts.");
            if (!Io.Confirmer("Créer la fiche manuellement ?")) return null;
            while (p.Nom == "") p.Nom = Io.Lire("Nom");
            p.Marque = Io.Lire("Marque (facultatif)");
            p.Categorie = Io.Lire("Catégorie");
        }
        else
        {
            Console.WriteLine($"\nTrouvé : {info.Nom} — {info.Marque} — {info.Conditionnement}");
            Console.WriteLine($"Nutri-Score : {(info.NutriScore == "" ? "n/d" : info.NutriScore)} | " +
                              $"Allergènes : {(info.Allergenes.Any() ? string.Join(", ", info.Allergenes.Select(NomAllergene)) : "aucun déclaré")}");

            var nom = Io.Lire($"Nom [{info.Nom}]");
            p.Nom = nom != "" ? nom : info.Nom;
            while (p.Nom == "") p.Nom = Io.Lire("Nom");
            p.Marque = info.Marque;
            p.Conditionnement = info.Conditionnement;
            p.NutriScore = info.NutriScore;
            p.Allergenes = info.Allergenes;
            p.DonneesOff = true;
            p.Categorie = ChoisirCategorie(info.Categories);
        }

        SaisirDetails(p);
        D.Produits.Add(p);
        Console.WriteLine("Produit ajouté au catalogue.");
        return p;
    }

    static string ChoisirCategorie(List<string> propositions)
    {
        // Open Food Facts classe du plus général au plus précis : on propose les plus précises
        var liste = propositions.TakeLast(6).Reverse().ToList();
        if (liste.Any())
        {
            Console.WriteLine("\nCatégories proposées :");
            for (int i = 0; i < liste.Count; i++) Console.WriteLine($"  {i + 1}. {liste[i]}");
        }
        while (true)
        {
            var s = Io.Lire("N° de catégorie, ou saisissez la vôtre (ex. Crèmerie)");
            if (int.TryParse(s, out var n) && n >= 1 && n <= liste.Count) return liste[n - 1];
            if (s != "" && !int.TryParse(s, out _)) return s;
            Console.WriteLine("  Choix invalide.");
        }
    }

    /// <summary>Saisie des données propres au magasin (que l'API ne fournit pas : prix, stock, etc.).</summary>
    static void SaisirDetails(Produit p)
    {
        p.Prix = Io.LireDecimal("Prix de vente TTC (€)");
        p.PrixAchat = Io.LireDecimal("Prix d'achat HT (€, 0 si inconnu)");
        p.Stock = Io.LireInt("Stock initial", 0);
        p.SeuilAlerte = Io.LireInt("Seuil d'alerte", 0);
        Console.WriteLine("TVA : 1. 5,5 %   2. 10 %   3. 20 %");
        p.TauxTva = Io.LireInt("Taux", 1, 3) switch { 1 => 0.055m, 2 => 0.10m, _ => 0.20m };
        p.DatePeremption = Io.LireDateOptionnelle("Date de péremption jj/mm/aaaa (Entrée = aucune)");
        if (D.Fournisseurs.Any())
        {
            foreach (var f in D.Fournisseurs) Console.WriteLine($"  {f.Id} - {f.Nom}");
            var fid = Io.LireInt("ID fournisseur (0 = aucun)", 0);
            if (D.Fournisseurs.Any(f => f.Id == fid)) p.FournisseurId = fid;
        }
    }

    // ============================================================
    //  MODIFICATION / SUPPRESSION / ACTUALISATION
    // ============================================================
    static void ModifierProduit()
    {
        AfficherProduits(D.Produits);
        var p = TrouverProduit(Io.Lire("\nCode-barres, ID ou nom du produit à modifier"));
        if (p == null) { Console.WriteLine("Introuvable."); Io.Pause(); return; }

        var nom = Io.Lire($"Nom [{p.Nom}]");
        if (nom != "") p.Nom = nom;
        var cat = Io.Lire($"Catégorie [{p.Categorie}]");
        if (cat != "") p.Categorie = cat;
        var prix = Io.Lire($"Prix TTC [{p.Prix:0.00}]");
        if (decimal.TryParse(prix.Replace('.', ','), System.Globalization.NumberStyles.Number, Io.Fr, out var np) && np >= 0)
            p.Prix = np;
        var achat = Io.Lire($"Prix d'achat HT [{p.PrixAchat:0.00}]");
        if (decimal.TryParse(achat.Replace('.', ','), System.Globalization.NumberStyles.Number, Io.Fr, out var na) && na >= 0)
            p.PrixAchat = na;
        var seuil = Io.Lire($"Seuil d'alerte [{p.SeuilAlerte}]");
        if (int.TryParse(seuil, out var ns) && ns >= 0) p.SeuilAlerte = ns;
        Console.WriteLine("Produit modifié.");
        Io.Pause();
    }

    static void SupprimerProduit()
    {
        AfficherProduits(D.Produits);
        var p = TrouverProduit(Io.Lire("\nCode-barres, ID ou nom du produit à supprimer"));
        if (p == null) { Console.WriteLine("Introuvable."); Io.Pause(); return; }
        if (Io.Confirmer($"Supprimer « {p.Nom} » ?")) { D.Produits.Remove(p); Console.WriteLine("Supprimé."); }
        Io.Pause();
    }

    /// <summary>Met à jour marque, conditionnement, Nutri-Score et allergènes (jamais le nom, le prix ni la catégorie).</summary>
    static void ActualiserDepuisOff()
    {
        var candidats = D.Produits.Where(p => p.CodeBarres != "").ToList();
        if (!candidats.Any()) { Console.WriteLine("Aucun produit avec code-barres."); Io.Pause(); return; }

        int ok = 0, absents = 0;
        foreach (var p in candidats)
        {
            Console.Write($"{Io.Tronq(p.Nom, 30),-30} ... ");
            var (info, erreur) = OpenFoodFacts.Rechercher(p.CodeBarres);
            if (erreur != null) { Console.WriteLine($"⚠ {erreur}"); break; }
            if (info == null) { Console.WriteLine("absent d'Open Food Facts"); absents++; continue; }

            p.Marque = info.Marque;
            p.Conditionnement = info.Conditionnement;
            p.NutriScore = info.NutriScore;
            p.Allergenes = info.Allergenes;
            p.DonneesOff = true;
            Console.WriteLine("à jour");
            ok++;
        }
        Console.WriteLine($"\n{ok} produit(s) actualisé(s), {absents} absent(s) de la base.");
        Io.Pause();
    }

    // ============================================================
    //  ALLERGÈNES
    // ============================================================
    static void RechercheSansAllergene()
    {
        Console.WriteLine($"\nAllergènes reconnus : {string.Join(", ", AllergenesFr.Values)}");
        var saisie = Io.Lire("Allergène à éviter").ToLower().Replace("oeufs", "œufs");
        var tag = AllergenesFr.FirstOrDefault(kv => kv.Value == saisie || kv.Key == saisie).Key;
        if (tag == null) { Console.WriteLine("Allergène non reconnu."); Io.Pause(); return; }

        var connus = D.Produits.Where(p => p.DonneesOff).ToList();
        var sans = connus.Where(p => !p.Allergenes.Contains(tag)).ToList();
        Console.WriteLine($"\nProduits dont la fiche ne déclare pas « {NomAllergene(tag)} » :");
        AfficherProduits(sans);
        var inconnus = D.Produits.Count - connus.Count;
        if (inconnus > 0)
            Console.WriteLine($"\n{inconnus} produit(s) sans données Open Food Facts ne sont pas listés (allergènes inconnus).");
        Console.WriteLine("Information indicative : toujours vérifier l'emballage du produit.");
        Io.Pause();
    }
}
