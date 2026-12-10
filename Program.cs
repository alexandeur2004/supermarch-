using System.Globalization;
using System.Text;

partial class Program
{
    static Employe Courant = null!;
    static Donnees D => Magasin.D;

    static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        CultureInfo.DefaultThreadCurrentCulture = Io.Fr;
        CultureInfo.CurrentCulture = Io.Fr;

        Magasin.Initialiser();

        if (!Connexion()) return;
        MenuPrincipal();
        Console.WriteLine("Les données étaient en mémoire : elles sont perdues. À bientôt !");
    }

    // ---------- Connexion ----------
    static bool Connexion()
    {
        for (int essai = 1; essai <= 3; essai++)
        {
            Io.Titre("SUPERMARCHÉ v2 (listes) — CONNEXION");
            Console.WriteLine("(Démo : Manager PIN 1234 — Caissier PIN 0000)\n");
            var pin = Io.Lire("Code PIN");
            var e = D.Employes.FirstOrDefault(x => Securite.Verifier(x, pin));
            if (e != null) { Courant = e; return true; }
            Console.WriteLine("Code incorrect.");
            Io.Pause();
        }
        return false;
    }

    static bool EstManager() => Courant.Role == Role.Manager;

    static bool ExigerManager()
    {
        if (EstManager()) return true;
        Console.WriteLine("Accès réservé aux managers.");
        Io.Pause();
        return false;
    }

    // ---------- Menu principal : chaque entrée est une lambda (Action) ----------
    static void MenuPrincipal()
    {
        var options = new List<(string Libelle, Action Executer, bool ManagerSeulement)>
        {
            ("Caisse (nouvelle vente)",          () => NouvelleVente(),    false),
            ("Retour / remboursement",           () => RetourProduit(),    false),
            ("Produits (Open Food Facts)",       () => MenuProduits(),     false),
            ("Stock et livraisons",              () => MenuStock(),        false),
            ("Clients et fidélité",              () => MenuClients(),      false),
            ("Fournisseurs        [manager]",    () => MenuFournisseurs(), true),
            ("Employés            [manager]",    () => MenuEmployes(),     true),
            ("Rapports            [manager]",    () => MenuRapports(),     true),
        };

        while (true)
        {
            // Filtre LINQ : un caissier ne voit pas les entrées réservées aux managers
            var visibles = options.Where(o => !o.ManagerSeulement || EstManager()).ToList();

            Io.Titre($"MENU PRINCIPAL — {Courant.Nom} ({Courant.Role})");
            for (int i = 0; i < visibles.Count; i++)
                Console.WriteLine($" {i + 1}. {visibles[i].Libelle}");
            Console.WriteLine(" 0. Quitter");

            var choix = Io.LireInt("\nChoix", 0, visibles.Count);
            if (choix == 0) return;
            visibles[choix - 1].Executer();
        }
    }

    // ---------- Rapports (tous en LINQ + lambdas) ----------
    static void MenuRapports()
    {
        while (true)
        {
            Io.Titre("RAPPORTS");
            Console.WriteLine(" 1. Bilan du jour");
            Console.WriteLine(" 2. Chiffre d'affaires par catégorie");
            Console.WriteLine(" 3. Top 5 des produits vendus");
            Console.WriteLine(" 4. Ventes par caissier");
            Console.WriteLine(" 5. Valeur du stock");
            Console.WriteLine(" 6. Marge brute (produits avec prix d'achat)");
            Console.WriteLine(" 0. Retour");
            switch (Io.LireInt("\nChoix", 0, 6))
            {
                case 1: BilanDuJour(); break;
                case 2:
                    D.Ventes.SelectMany(v => v.Lignes)
                        .GroupBy(l => l.Categorie)
                        .OrderByDescending(g => g.Sum(l => l.TotalTtc))
                        .ToList()
                        .ForEach(g => Console.WriteLine($"{g.Key,-20} {Io.Eur(g.Sum(l => l.TotalTtc)),12}"));
                    Io.Pause(); break;
                case 3:
                    D.Ventes.SelectMany(v => v.Lignes)
                        .GroupBy(l => l.Nom)
                        .OrderByDescending(g => g.Sum(l => l.Quantite))
                        .Take(5)
                        .ToList()
                        .ForEach(g => Console.WriteLine($"{g.Key,-26} {g.Sum(l => l.Quantite),6} unités"));
                    Io.Pause(); break;
                case 4:
                    D.Ventes.GroupBy(v => v.CaissierId)
                        .Select(g => new
                        {
                            Nom = D.Employes.FirstOrDefault(e => e.Id == g.Key)?.Nom ?? "Inconnu",
                            Nb = g.Count(),
                            Total = g.Sum(v => v.NetAPayer)
                        })
                        .OrderByDescending(x => x.Total)
                        .ToList()
                        .ForEach(x => Console.WriteLine($"{x.Nom,-20} {x.Nb,4} ventes {Io.Eur(x.Total),12}"));
                    Io.Pause(); break;
                case 5:
                    Console.WriteLine($"\nValeur du stock (prix de vente TTC) : {Io.Eur(D.Produits.Sum(p => p.Prix * p.Stock))}");
                    Console.WriteLine($"Références : {D.Produits.Count} — Unités : {D.Produits.Sum(p => p.Stock)}");
                    Io.Pause(); break;
                case 6: MargeBrute(); break;
                case 0: return;
            }
        }
    }

    static void BilanDuJour()
    {
        var jour = D.Ventes.Where(v => v.Date.Date == DateTime.Today).ToList();
        var remboursements = D.Retours.Where(r => r.Date.Date == DateTime.Today).Sum(r => r.Montant);
        var brut = jour.Sum(v => v.NetAPayer);

        Console.WriteLine($"\nVentes : {jour.Count}");
        Console.WriteLine($"CA TTC brut : {Io.Eur(brut)}");
        Console.WriteLine($"Remboursements : -{Io.Eur(remboursements)}");
        Console.WriteLine($"CA TTC net : {Io.Eur(brut - remboursements)}");
        Console.WriteLine($"TVA incluse (brute) : {Io.Eur(jour.Sum(v => v.TvaIncluse))}");
        Console.WriteLine($"Panier moyen : {Io.Eur(jour.Any() ? jour.Average(v => v.NetAPayer) : 0)}");
        Console.WriteLine($"Espèces : {Io.Eur(jour.Where(v => v.ModePaiement == "Espèces").Sum(v => v.NetAPayer))}");
        Console.WriteLine($"Carte : {Io.Eur(jour.Where(v => v.ModePaiement == "Carte").Sum(v => v.NetAPayer))}");
        Io.Pause();
    }

    static void MargeBrute()
    {
        var lignes = D.Ventes.SelectMany(v => v.Lignes).Where(l => l.PrixAchat > 0).ToList();
        decimal MargeLigne(LigneVente l) => l.TotalHt - l.PrixAchat * l.Quantite;

        var marge = lignes.Sum(MargeLigne);
        var ht = lignes.Sum(l => l.TotalHt);
        Console.WriteLine($"\nMarge brute : {Io.Eur(marge)} sur {Io.Eur(ht)} de ventes HT" +
                          (ht > 0 ? $" ({marge / ht:P1})" : ""));
        lignes.GroupBy(l => l.Categorie)
              .OrderByDescending(g => g.Sum(MargeLigne))
              .ToList()
              .ForEach(g => Console.WriteLine($"  {g.Key,-20} {Io.Eur(g.Sum(MargeLigne)),12}"));
        Io.Pause();
    }
}
