enum Role { Caissier, Manager }

class Produit
{
    public int Id { get; set; }
    public string CodeBarres { get; set; } = "";          // EAN-8 / EAN-13 (vide pour les produits au poids)
    public string Nom { get; set; } = "";
    public string Marque { get; set; } = "";
    public string Categorie { get; set; } = "";
    public string Conditionnement { get; set; } = "";     // ex. "1 L", "400 g"
    public decimal Prix { get; set; }                     // prix de vente TTC
    public decimal PrixAchat { get; set; }                // prix d'achat HT (0 = inconnu)
    public int Stock { get; set; }
    public int SeuilAlerte { get; set; } = 10;
    public decimal TauxTva { get; set; } = 0.055m;
    public DateTime? DatePeremption { get; set; }
    public int FournisseurId { get; set; }

    // Données issues d'Open Food Facts
    public bool DonneesOff { get; set; }
    public string NutriScore { get; set; } = "";          // A à E, vide si inconnu
    public List<string> Allergenes { get; set; } = new(); // tags normalisés : milk, gluten...
}

class Client
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string Telephone { get; set; } = "";
    public int Points { get; set; }
}

class Employe
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public Role Role { get; set; }
    public string PinHash { get; set; } = "";
    public string Sel { get; set; } = "";
}

class Fournisseur
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string Telephone { get; set; } = "";
}

class LigneVente
{
    public int ProduitId { get; set; }
    public string Nom { get; set; } = "";
    public string Categorie { get; set; } = "";
    public decimal PrixUnitaire { get; set; }
    public decimal PrixAchat { get; set; }
    public int Quantite { get; set; }
    public decimal TauxTva { get; set; }
    public decimal TotalTtc => PrixUnitaire * Quantite;
    public decimal TotalHt => TotalTtc / (1 + TauxTva);
    public decimal TvaIncluse => TotalTtc - TotalHt;
}

class Vente
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public int CaissierId { get; set; }
    public int? ClientId { get; set; }
    public List<LigneVente> Lignes { get; set; } = new();
    public decimal RemiseFidelite { get; set; }
    public string ModePaiement { get; set; } = "";
    public decimal SousTotal => Lignes.Sum(l => l.TotalTtc);
    public decimal TvaIncluse => Lignes.Sum(l => l.TvaIncluse);
    public decimal NetAPayer => SousTotal - RemiseFidelite;
}

class Retour
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public int VenteId { get; set; }
    public int ProduitId { get; set; }
    public string ProduitNom { get; set; } = "";
    public int Quantite { get; set; }
    public decimal Montant { get; set; }
    public bool RemisEnStock { get; set; }
    public int EmployeId { get; set; }
}

class Livraison
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public int ProduitId { get; set; }
    public string ProduitNom { get; set; } = "";
    public int Quantite { get; set; }
    public int FournisseurId { get; set; }
    public int EmployeId { get; set; }
}

class Donnees
{
    public List<Produit> Produits { get; set; } = new();
    public List<Client> Clients { get; set; } = new();
    public List<Employe> Employes { get; set; } = new();
    public List<Fournisseur> Fournisseurs { get; set; } = new();
    public List<Vente> Ventes { get; set; } = new();
    public List<Retour> Retours { get; set; } = new();
    public List<Livraison> Livraisons { get; set; } = new();
    public int ProchainId { get; set; } = 1;
    public int NouvelId() => ProchainId++;
}
