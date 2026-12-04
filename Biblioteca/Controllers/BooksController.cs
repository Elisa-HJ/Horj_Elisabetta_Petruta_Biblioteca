using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;
using Biblioteca.Data;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.ML;

namespace Biblioteca.Controllers;

public class BooksController : Controller
{
    private readonly LibraryContext _context;
    private readonly ILogger<BooksController> _logger;

    public BooksController(LibraryContext context, ILogger<BooksController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // GET: Books
    public async Task<IActionResult> Index(string? sortOrder, string? currentFilter,
        string? searchString, int? genreId, int? pageNumber)
    {
        ViewData["CurrentSort"] = sortOrder;
        ViewData["TitleSortParm"] = sortOrder == "title" ? "title_desc" : "title";
        ViewData["AuthorSortParm"] = sortOrder == "author" ? "author_desc" : "author";
        ViewData["PriceSortParm"] = sortOrder == "price" ? "price_desc" : "price";

        if (searchString != null)
        {
            pageNumber = 1;
        }
        else
        {
            searchString = currentFilter;
        }

        ViewData["CurrentFilter"] = searchString;
        ViewData["CurrentGenre"] = genreId;
        ViewData["Genres"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name", genreId);

        var books = _context.Book.AsQueryable();

        if (!string.IsNullOrEmpty(searchString))
        {
            books = books.Where(b => b.Title.Contains(searchString));
        }

        // [V3] A0: Filtru după gen (listă)
        if (genreId.HasValue)
        {
            books = books.Where(b => b.GenreID == genreId.Value);
        }

        books = sortOrder switch
        {
            "title" => books.OrderBy(b => b.Title),
            "title_desc" => books.OrderByDescending(b => b.Title),
            "author" => books.OrderBy(b => b.Author!.LastName).ThenBy(b => b.Author!.FirstName),
            "author_desc" => books.OrderByDescending(b => b.Author!.LastName).ThenByDescending(b => b.Author!.FirstName),
            "price" => books.OrderBy(b => b.Price),
            "price_desc" => books.OrderByDescending(b => b.Price),
            _ => books.OrderByDescending(b => b.Year) // [V2] B0: an, descrescător
        };

        var rows = books.Select(b => new BookListItem(b.ID, b.Title,
            b.Author != null ? b.Author.FirstName + " " + b.Author.LastName : "",
            b.Genre != null ? b.Genre.Name : "",
            b.Price, b.Orders.Count));

        const int pageSize = 4; // [V1] A0: 4 cărți pe pagină
        return View(await PaginatedList<BookListItem>.CreateAsync(rows, pageNumber ?? 1, pageSize));
    }

    // GET: Books/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book
            .Include(b => b.Author)
            .Include(b => b.Genre)
            .Include(b => b.Orders).ThenInclude(o => o.Customer)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.ID == id);

        if (book == null)
        {
            return NotFound();
        }

        return View(book);
    }

    // GET: BOOKS/Create
    public IActionResult Create()
    {
        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName");
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name");
        return View();
    }

    // POST: BOOKS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("ID,Title,Year,Price,Description,AuthorID,Author,GenreID,Genre,Orders,Publishers")] Book book)
    {
        if (ModelState.IsValid)
        {
            _context.Add(book);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName");
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name");
        return View(book);
    }

    // --- VARIANTE VECHI PENTRU EDIT ---

    // GET: BOOKS/Edit/5
    //public async Task<IActionResult> Edit(int? id)
    //{
    //   if (id == null)
    //    {
    //        return NotFound();
    //    }
    //    var book = await _context.Book.FindAsync(id);
    //    if (book == null)
    //    {
    //        return NotFound();
    //    }
    //    return View(book);
    //}

    // POST: BOOKS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    //[HttpPost]
    //[ValidateAntiForgeryToken]
    //public async Task<IActionResult> Edit(int? id, [Bind("ID,Title,Year,Price,Description,AuthorID,Author,GenreID,Genre,Orders,Publishers")] Book book)
    //{
    //    if (id != book.ID)
    //    {
    //        return NotFound();
    //    }
    //
    //    if (ModelState.IsValid)
    //    {
    //        try
    //        {
    //            _context.Update(book);
    //            await _context.SaveChangesAsync();
    //        }
    //        catch (DbUpdateConcurrencyException)
    //        {
    //            if (!BookExists(book.ID))
    //            {
    //                return NotFound();
    //            }
    //            else
    //            {
    //                throw;
    //            }
    //        }
    //         return RedirectToAction(nameof(Index));
    //    }
    //    return View(book);
    //}

    // VARIANTE VULNERABILĂ: doar pentru experiment
    //[HttpPost]
    //[ValidateAntiForgeryToken]
    //public async Task<IActionResult> Edit(int id, Book book)
    //{
    //    if (id != book.ID) return NotFound();
    //    _context.Update(book); // scrie TOATE coloanele
    //    await _context.SaveChangesAsync();
    //    return RedirectToAction(nameof(Index));
    //}

    // --- APĂRAREA 2: VIEWMODEL ---
    // GET: Books/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var book = await _context.Book.FindAsync(id);
        if (book == null) return NotFound();

        var vm = new BookEditViewModel
        {
            ID = book.ID,
            Title = book.Title,
            Price = book.Price,
            AuthorID = book.AuthorID,
            GenreID = book.GenreID
        };

        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName");
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name");
        return View(vm);
    }

    // POST: Books/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BookEditViewModel vm)
    {
        if (id != vm.ID) return NotFound();

        if (!ModelState.IsValid)
        {
            ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName");
            ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name");
            return View(vm);
        }

        var book = await _context.Book.FindAsync(id);
        if (book == null) return NotFound();

        book.Title = vm.Title;
        book.Price = vm.Price;
        book.AuthorID = vm.AuthorID;
        book.GenreID = vm.GenreID;

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // GET: BOOKS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null)
        {
            return NotFound();
        }

        return View(book);
    }

    // POST: BOOKS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var book = await _context.Book.FindAsync(id);
        if (book != null)
        {
            _context.Book.Remove(book);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private bool BookExists(int? id)
    {
        return _context.Book.Any(e => e.ID == id);
    }

    public record SuggestGenreRequest(string Description);

    [HttpPost]
    public IActionResult SuggestGenre([FromBody] SuggestGenreRequest req,
        [FromServices] PredictionEnginePool<BookText, GenrePrediction> pool)
    {
        if (string.IsNullOrWhiteSpace(req.Description))
            return BadRequest("Descrierea este goală.");
        var p = pool.Predict("GenreClassifier", new BookText { Description = req.Description });
        return Json(new { genre = p.Genre, confidence = p.Score.Max() });
    }
}