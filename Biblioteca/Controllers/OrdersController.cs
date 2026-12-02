using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Data;
using Biblioteca.Models;

namespace Biblioteca.Controllers;

public class OrdersController : Controller
{
    private readonly LibraryContext _context;

    public OrdersController(LibraryContext context)
    {
        _context = context;
    }

    // GET: Orders
    public async Task<IActionResult> Index(int? customerId)
    {
        ViewData["Customers"] = new SelectList(_context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", customerId);
        ViewData["SelectedCustomerId"] = customerId;

        var orders = _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .AsQueryable();

        if (customerId.HasValue)
        {
            orders = orders.Where(o => o.CustomerID == customerId.Value);
        }

        var list = await orders
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();

        return View(list);
    }

    // GET: Orders/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var order = await _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .FirstOrDefaultAsync(m => m.OrderID == id);

        if (order == null) return NotFound();
        return View(order);
    }

    // GET: Orders/Create
    public IActionResult Create()
    {
        ViewData["BookID"] = new SelectList(_context.Book.OrderBy(b => b.Title), "ID", "Title");
        ViewData["CustomerID"] = new SelectList(_context.Customer.OrderBy(c => c.Name), "CustomerID", "Name");
        return View(new OrderViewModel { OrderDate = DateTime.Today });
    }

    // POST: Orders/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OrderViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var order = new Order
            {
                CustomerID = vm.CustomerID,
                BookID = vm.BookID,
                OrderDate = vm.OrderDate
            };
            _context.Add(order);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        ViewData["BookID"] = new SelectList(_context.Book.OrderBy(b => b.Title), "ID", "Title", vm.BookID);
        ViewData["CustomerID"] = new SelectList(_context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", vm.CustomerID);
        return View(vm);
    }

    // GET: Orders/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var order = await _context.Order.FindAsync(id);
        if (order == null) return NotFound();

        var vm = new OrderViewModel
        {
            ID = order.OrderID,
            CustomerID = order.CustomerID,
            BookID = order.BookID,
            OrderDate = order.OrderDate
        };

        ViewData["BookID"] = new SelectList(_context.Book.OrderBy(b => b.Title), "ID", "Title", vm.BookID);
        ViewData["CustomerID"] = new SelectList(_context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", vm.CustomerID);
        return View(vm);
    }

    // POST: Orders/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, OrderViewModel vm)
    {
        if (id != vm.ID) return NotFound();

        if (ModelState.IsValid)
        {
            var order = await _context.Order.FindAsync(id);
            if (order == null) return NotFound();

            order.CustomerID = vm.CustomerID;
            order.BookID = vm.BookID;
            order.OrderDate = vm.OrderDate;

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        ViewData["BookID"] = new SelectList(_context.Book.OrderBy(b => b.Title), "ID", "Title", vm.BookID);
        ViewData["CustomerID"] = new SelectList(_context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", vm.CustomerID);
        return View(vm);
    }

    // GET: Orders/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var order = await _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .FirstOrDefaultAsync(m => m.OrderID == id);

        if (order == null) return NotFound();
        return View(order);
    }

    // POST: Orders/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var order = await _context.Order.FindAsync(id);
        if (order != null)
        {
            _context.Order.Remove(order);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}