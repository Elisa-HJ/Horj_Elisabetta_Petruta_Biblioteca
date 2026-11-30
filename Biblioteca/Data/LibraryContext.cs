using Microsoft.EntityFrameworkCore;

public class LibraryContext(DbContextOptions<LibraryContext> options) : DbContext(options)
{
    public DbSet<Biblioteca.Models.Book> Book { get; set; } = default!;
    public DbSet<Biblioteca.Models.Genre> Genre { get; set; } = default!;
}