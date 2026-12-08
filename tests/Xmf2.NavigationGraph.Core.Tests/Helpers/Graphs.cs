namespace Xmf2.NavigationGraph.Core.Tests.Helpers;

public static class Graphs
{
	public static readonly (string from, string to)[] Modules =
	{
		(null, "Home"), ("Home", "Indicateurs"), ("Indicateurs", "Categorie"), ("Home", "Annuaire")
	};

	public static readonly (string from, string to)[] ProductLoop =
	{
		(null, "Home"), ("Home", "Produit"), ("Produit", "Similaire"), ("Similaire", "Produit")
	};

	public static readonly (string from, string to)[] LibraryLink =
	{
		(null, "Home"), ("Home", "News"), ("News", "Detail"), ("Home", "Library")
	};

	public static readonly (string from, string to)[] Graph =
	{
		(null, "Home"), (null, "Notifs"),
		("Home", "Indicateurs"), ("Home", "Annuaire"), ("Home", "Fiche{id}"),
		("Notifs", "Indicateurs"),
		("Indicateurs", "Categorie"), ("Categorie", "Indicateurs"), ("Categorie", "Fiche"),
		("Annuaire", "Fiche"), ("Fiche", "Annuaire"), ("Fiche", "Fiche")
	};
}
