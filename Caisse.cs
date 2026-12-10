partial class Program
{
    // ============================================================
    //  CAISSE
    // ============================================================
    static void NouvelleVente()
    {
        Io.Titre("CAISSE — NOUVELLE VENTE");
        var vente = new Vente { Id = D.NouvelId(), Date = DateTime.Now, CaissierId = Courant.Id };

        // Client (optionnel)
        Client? client = null;
        var tel = Io.Lire("Téléphone client (Entrée = sans carte fidélité)");
        if (tel != "")
        {
            client = D.Clients.FirstOrDefault(c => c.Telephone == tel);
            if (client == null) Console.WriteLine("Client introuvable.");
            else Console.WriteLine($"Client : {client.Nom} — {client.Points} points");
        }
        vente.ClientId = client?.Id;

        // Saisie des articles : code-barres, ID ou nom
        while (true)
        {
            Console.WriteLine($"\nPanier : {vente.Lignes.Sum(l => l.Quantite)} article(s) — {Io.Eur(vente.SousTotal)}");
            var saisie = Io.Lire("Code-barres, ID ou nom (F = terminer, A = annuler, ? = liste)");
            if (saisie.Equals("F", StringComparison.OrdinalIgnoreCase)) break;
            if (saisie.Equals("A", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Vente annulée.");
                Io.Pause();
                return;
            }
            if (saisie == "?") { AfficherProduits(D.Produits); continue; }
            if (saisie == "") continue;

            Produit? p;
            if (saisie.Length >= 8 && saisie.All(char.IsDigit))
            {
                p = D.Produits.FirstOrDefault(x => x.CodeBarres == saisie);
                if (p == null)
                {
                    Console.WriteLine("Code-barres inconnu dans le catalogue.");
                    if (EstManager() && Io.Confirmer("Le chercher sur Open Food Facts et l'ajouter ?"))
                        p = ImporterProduit(saisie);
                    if (p == null) continue;
                }
            }
            else p = TrouverProduit(saisie);

            if (p == null) { Console.WriteLine("Produit introuvable."); continue; }
            if (p.DatePeremption.HasValue && p.DatePeremption.Value < DateTime.Today)
            {
                Console.WriteLine("⚠ Produit périmé : vente impossible.");
                continue;
            }

            var dejaPris = vente.Lignes.Where(l => l.ProduitId == p.Id).Sum(l => l.Quantite);
            var dispo = p.Stock - dejaPris;
            Console.WriteLine($"{p.Nom} — {Io.Eur(p.Prix)} — disponible : {dispo}");
            if (dispo <= 0) { Console.WriteLine("Rupture de stock."); continue; }

            var qte = Io.LireInt("Quantité", 1, dispo);
            var ligne = vente.Lignes.FirstOrDefault(l => l.ProduitId == p.Id);
            if (ligne != null) ligne.Quantite += qte;
            else vente.Lignes.Add(new LigneVente
            {
                ProduitId = p.Id, Nom = p.Nom, Categorie = p.Categorie, PrixUnitaire = p.Prix,
                PrixAchat = p.PrixAchat, Quantite = qte, TauxTva = p.TauxTva
            });
        }

        if (!vente.Lignes.Any()) { Console.WriteLine("Panier vide."); Io.Pause(); return; }

        // Remise fidélité : 100 points = 5 €
        if (client != null && client.Points >= 100)
        {
            int blocsMax = Math.Min(client.Points / 100, (int)(vente.SousTotal / 5));
            if (blocsMax > 0 && Io.Confirmer($"Utiliser {blocsMax * 100} points pour {Io.Eur(blocsMax * 5)} de remise ?"))
            {
                vente.RemiseFidelite = blocsMax * 5;
                client.Points -= blocsMax * 100;
            }
        }

        // Paiement
        Console.WriteLine($"\nNET À PAYER : {Io.Eur(vente.NetAPayer)}");
        Console.WriteLine("1. Espèces   2. Carte bancaire");
        var mode = Io.LireInt("Mode de paiement", 1, 2);
        if (mode == 1)
        {
            vente.ModePaiement = "Espèces";
            decimal recu;
            while ((recu = Io.LireDecimal("Montant reçu")) < vente.NetAPayer)
                Console.WriteLine("  Montant insuffisant.");
            Console.WriteLine($"Monnaie à rendre : {Io.Eur(recu - vente.NetAPayer)}");
        }
        else vente.ModePaiement = "Carte";

        // Mise à jour du stock et des points
        foreach (var l in vente.Lignes)
            D.Produits.First(p => p.Id == l.ProduitId).Stock -= l.Quantite;
        if (client != null) client.Points += (int)(vente.NetAPayer / 10);

        D.Ventes.Add(vente);
        AfficherTicket(vente, client);
        Io.Pause();
    }

    static void AfficherTicket(Vente v, Client? client)
    {
        Console.WriteLine("\n" + new string('-', 44));
        Console.WriteLine("            SUPERMARCHÉ CSHARP");
        Console.WriteLine($"  Ticket n°{v.Id}   {v.Date:dd/MM/yyyy HH:mm}");
        Console.WriteLine($"  Caissier : {Courant.Nom}");
        Console.WriteLine(new string('-', 44));
        foreach (var l in v.Lignes)
            Console.WriteLine($"{Io.Tronq(l.Nom, 20),-20} {l.Quantite,3} x {l.PrixUnitaire,6:0.00} {l.TotalTtc,7:0.00}");
        Console.WriteLine(new string('-', 44));
        Console.WriteLine($"{"Sous-total",-30}{Io.Eur(v.SousTotal),14}");
        if (v.RemiseFidelite > 0)
            Console.WriteLine($"{"Remise fidélité",-30}{"-" + Io.Eur(v.RemiseFidelite),14}");
        Console.WriteLine($"{"NET À PAYER",-30}{Io.Eur(v.NetAPayer),14}");
        Console.WriteLine($"{"dont TVA",-30}{Io.Eur(v.TvaIncluse),14}");
        Console.WriteLine($"Paiement : {v.ModePaiement}");
        if (client != null) Console.WriteLine($"Solde fidélité : {client.Points} points");
        Console.WriteLine("        Merci de votre visite !");
        Console.WriteLine(new string('-', 44));
    }

    // ============================================================
    //  RETOUR / REMBOURSEMENT
    // ============================================================
    static void RetourProduit()
    {
        Io.Titre("RETOUR / REMBOURSEMENT");
        var vente = D.Ventes.FirstOrDefault(v => v.Id == Io.LireInt("N° de ticket"));
        if (vente == null) { Console.WriteLine("Ticket introuvable."); Io.Pause(); return; }
        if ((DateTime.Now - vente.Date).TotalDays > 30)
        {
            Console.WriteLine("Ticket de plus de 30 jours : retour refusé.");
            Io.Pause();
            return;
        }

        int Restant(LigneVente l) => l.Quantite -
            D.Retours.Where(r => r.VenteId == vente.Id && r.ProduitId == l.ProduitId).Sum(r => r.Quantite);

        Console.WriteLine($"\nTicket n°{vente.Id} du {vente.Date:dd/MM/yyyy HH:mm}");
        foreach (var l in vente.Lignes)
            Console.WriteLine($"{l.ProduitId,4} {Io.Tronq(l.Nom, 24),-24} acheté {l.Quantite,3}  retournable {Restant(l),3}");

        var ligne = vente.Lignes.FirstOrDefault(l => l.ProduitId == Io.LireInt("\nID du produit à retourner"));
        if (ligne == null) { Console.WriteLine("Produit absent du ticket."); Io.Pause(); return; }
        var restant = Restant(ligne);
        if (restant <= 0) { Console.WriteLine("Tout a déjà été retourné."); Io.Pause(); return; }

        var qte = Io.LireInt("Quantité retournée", 1, restant);

        // Si une remise fidélité a été appliquée, le remboursement est proratisé
        var coef = vente.SousTotal > 0 ? vente.NetAPayer / vente.SousTotal : 1;
        var montant = Math.Round(ligne.PrixUnitaire * qte * coef, 2);

        var remis = Io.Confirmer("Remettre le produit en stock (emballage intact, non périssable) ?");
        if (remis)
        {
            var p = D.Produits.FirstOrDefault(x => x.Id == ligne.ProduitId);
            if (p != null) p.Stock += qte;
        }

        D.Retours.Add(new Retour
        {
            Id = D.NouvelId(), Date = DateTime.Now, VenteId = vente.Id, ProduitId = ligne.ProduitId,
            ProduitNom = ligne.Nom, Quantite = qte, Montant = montant, RemisEnStock = remis, EmployeId = Courant.Id
        });
        Console.WriteLine($"\nÀ rembourser au client : {Io.Eur(montant)}");
        Io.Pause();
    }
}
