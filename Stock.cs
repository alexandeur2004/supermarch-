partial class Program
{
    static void MenuStock()
    {
        while (true)
        {
            Io.Titre("STOCK ET LIVRAISONS");
            Console.WriteLine(" 1. Produits en stock bas / rupture");
            Console.WriteLine(" 2. Produits périmés ou bientôt périmés (7 jours)");
            Console.WriteLine(" 3. Réceptionner une livraison");
            Console.WriteLine(" 4. Historique des livraisons");
            Console.WriteLine(" 5. Retirer du stock (casse, démarque)  [manager]");
            Console.WriteLine(" 6. Suggestions de réapprovisionnement par fournisseur");
            Console.WriteLine(" 0. Retour");
            switch (Io.LireInt("\nChoix", 0, 6))
            {
                case 1:
                    AfficherProduits(D.Produits.Where(p => p.Stock <= p.SeuilAlerte).OrderBy(p => p.Stock));
                    Io.Pause(); break;
                case 2:
                    AfficherProduits(D.Produits
                        .Where(p => p.DatePeremption.HasValue && p.DatePeremption.Value <= DateTime.Today.AddDays(7))
                        .OrderBy(p => p.DatePeremption));
                    Io.Pause(); break;
                case 3: ReceptionLivraison(); break;
                case 4: HistoriqueLivraisons(); break;
                case 5: if (ExigerManager()) RetraitStock(); break;
                case 6: SuggestionsReassort(); break;
                case 0: return;
            }
        }
    }

    static void ReceptionLivraison()
    {
        AfficherProduits(D.Produits);
        var p = TrouverProduit(Io.Lire("\nCode-barres, ID ou nom du produit livré"));
        if (p == null) { Console.WriteLine("Introuvable."); Io.Pause(); return; }

        var qte = Io.LireInt("Quantité reçue", 1);
        p.Stock += qte;
        var dt = Io.LireDateOptionnelle("Nouvelle date de péremption jj/mm/aaaa (Entrée = inchangée)");
        if (dt.HasValue) p.DatePeremption = dt;

        D.Livraisons.Add(new Livraison
        {
            Id = D.NouvelId(), Date = DateTime.Now, ProduitId = p.Id, ProduitNom = p.Nom,
            Quantite = qte, FournisseurId = p.FournisseurId, EmployeId = Courant.Id
        });
        Console.WriteLine($"Stock de « {p.Nom} » : {p.Stock}");
        Io.Pause();
    }

    static void HistoriqueLivraisons()
    {
        var lignes = D.Livraisons
            .OrderByDescending(l => l.Date)
            .Select(l => $"{l.Date:dd/MM/yyyy HH:mm}  {Io.Tronq(l.ProduitNom, 24),-24} +{l.Quantite,-5} " +
                         (D.Fournisseurs.FirstOrDefault(f => f.Id == l.FournisseurId)?.Nom ?? "?"))
            .ToList();

        if (!lignes.Any()) Console.WriteLine("Aucune livraison enregistrée.");
        else lignes.ForEach(l => Console.WriteLine(l));
        Io.Pause();
    }

    static void RetraitStock()
    {
        AfficherProduits(D.Produits);
        var p = TrouverProduit(Io.Lire("\nCode-barres, ID ou nom du produit"));
        if (p == null) { Console.WriteLine("Introuvable."); Io.Pause(); return; }
        if (p.Stock == 0) { Console.WriteLine("Stock déjà à zéro."); Io.Pause(); return; }

        var qte = Io.LireInt("Quantité à retirer", 1, p.Stock);
        p.Stock -= qte;
        Console.WriteLine($"Stock de « {p.Nom} » : {p.Stock}");
        Io.Pause();
    }

    /// <summary>Regroupe (GroupBy) les produits à réapprovisionner par fournisseur.</summary>
    static void SuggestionsReassort()
    {
        var groupes = D.Produits
            .Where(p => p.Stock <= p.SeuilAlerte)
            .GroupBy(p => p.FournisseurId)
            .OrderBy(g => g.Key)
            .ToList();

        if (!groupes.Any()) { Console.WriteLine("\nAucun réapprovisionnement nécessaire."); Io.Pause(); return; }

        foreach (var g in groupes)
        {
            var nomFournisseur = D.Fournisseurs.FirstOrDefault(f => f.Id == g.Key)?.Nom ?? "Sans fournisseur";
            Console.WriteLine($"\n{nomFournisseur}");
            foreach (var p in g.OrderBy(x => x.Stock))
                Console.WriteLine($"  {Io.Tronq(p.Nom, 26),-26} stock {p.Stock,4}  → suggestion : {Math.Max(p.SeuilAlerte * 3 - p.Stock, 1)}");
        }
        Console.WriteLine("\n(Suggestion = de quoi remonter à 3 fois le seuil d'alerte.)");
        Io.Pause();
    }
}
