namespace Biblioteca.Models;

public record AuthorBookRow(string Title, string Genre, decimal Price, int OrdersCount);

public class AuthorDetailsViewModel
{
    public int ID { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string FullName => $"{FirstName} {LastName}";

    public List<AuthorBookRow> Books { get; set; } = [];
    public int TotalOrders { get; set; }
    public string MostOrderedBook { get; set; } = "-";
}