using Biblioteca.Api;
using Biblioteca.Data;
using Biblioteca.Models;
using Biblioteca.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.ML;
using OllamaSharp;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("LibraryContext") ?? throw new InvalidOperationException("Connection string 'LibraryContext' not found.");

builder.Services.AddDbContext<LibraryContext>(options => options.UseSqlServer(connectionString));

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddValidation(); // validare automată pentru Minimal API
builder.Services.AddOpenApi();

IChatClient chat = new OllamaApiClient(new Uri("http://localhost:11434"), "llama3.2:1b");
builder.Services.AddChatClient(chat);

builder.Services
    .AddPredictionEnginePool<BookRating, BookRatingPrediction>()
    .FromFile(modelName: "BookRecommender",
              filePath: "MLModels/BookRecommender.zip",
              watchForChanges: true);

builder.Services.AddPredictionEnginePool<BookText, GenrePrediction>()
    .FromFile(modelName: "GenreClassifier",
              filePath: "MLModels/GenreClassifier.zip",
              watchForChanges: true);

builder.Services.AddScoped<RecommenderTrainer>();

builder.Services.AddGrpc();
builder.Services.AddScoped<RecommendationService>();

builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithToolsFromAssembly();

builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(
    new OllamaApiClient(new Uri("http://localhost:11434"), "embeddinggemma"));
builder.Services.AddSingleton<DocumentIndex>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    var index = scope.ServiceProvider.GetRequiredService<DocumentIndex>();
    await index.BuildAsync(db, Path.Combine(app.Environment.ContentRootPath, "Docs", "regulament.md"));
}

app.MapMcp("/mcp");

app.MapGrpcService<RecommenderGrpcService>();

app.MapLibraryApi();

app.MapPost("/api/v2/books/{id:int}/pitch", async (int id, LibraryContext db, IChatClient ai) =>
{
    var b = await db.Book.Include(x => x.Author).Include(x => x.Genre)
                .FirstOrDefaultAsync(x => x.ID == id);
    if (b is null) return Results.NotFound();

    List<ChatMessage> messages =
    [
        new(ChatRole.System, "Esti bibliotecar. Răspunde în română, în cel mult 2 propozitii."),
        new(ChatRole.User, $"Recomandă „{b.Title}” de {b.Author?.FullName} " +
                           $"({b.Genre?.Name}). Descriere: {b.Description}")
    ];
    ChatResponse r = await ai.GetResponseAsync(messages);
    return Results.Ok(new { b.Title, Pitch = r.Text });
});

app.MapGet("/api/v2/ask", async (string q, IChatClient ai) =>
    (await ai.GetResponseAsync(q)).Text);

app.MapGet("/api/v2/readers/{id:int}/recommendations",
    async (int id, int? top, LibraryContext db,
           PredictionEnginePool<BookRating, BookRatingPrediction> pool) =>
    {
        var n = Math.Clamp(top ?? 5, 1, 20);

        var rated = await db.Rating.Where(r => r.ReaderId == id)
                                   .Select(r => r.BookID).ToListAsync();
        var candidates = await db.Book.AsNoTracking()
            .Where(b => !rated.Contains(b.ID))
            .Select(b => new { b.ID, b.Title }).ToListAsync();

        var recs = candidates
            .Select(b => new RecommendationDto(b.ID, b.Title,
                pool.Predict("BookRecommender",
                    new BookRating { UserId = id, BookId = b.ID }).Score, false))
            .Where(r => !float.IsNaN(r.Score))
            .OrderByDescending(r => r.Score)
            .Take(n).ToList();

        if (recs.Count == 0)        // cold start: regula echipei
        {
            // --- R1: cărțile cu cele mai multe evaluări ---
            //recs = await db.Rating
            //    .GroupBy(r => new { r.BookID, r.Book.Title })
            //    .Select(g => new { g.Key.BookID, g.Key.Title, Count = g.Count(), Avg = g.Average(x => (float)x.Stars) })
            //    .OrderByDescending(x => x.Count)
            //    .Take(n)
            //    .Select(x => new RecommendationDto(x.BookID, x.Title, x.Avg, true))
            //    .ToListAsync();

            // --- R2: cea mai mare medie a notelor, fără prag ---
            // recs = await db.Rating
            //     .GroupBy(r => new { r.BookID, r.Book.Title })
            //     .Select(g => new { g.Key.BookID, g.Key.Title, Count = g.Count(), Avg = g.Average(x => (float)x.Stars) })
            //     .OrderByDescending(x => x.Avg)
            //     .Take(n)
            //     .Select(x => new RecommendationDto(x.BookID, x.Title, x.Avg, true))
            //     .ToListAsync();

            // --- R3: cea mai mare medie, cu minimum N evaluări (ex: N = 5) ---
            recs = await db.Rating
                 .GroupBy(r => new { r.BookID, r.Book.Title })
                 .Select(g => new { g.Key.BookID, g.Key.Title, Count = g.Count(), Avg = g.Average(x => (float)x.Stars) })
                 .Where(x => x.Count >= 5)
                 .OrderByDescending(x => x.Avg)
                 .Take(n)
                 .Select(x => new RecommendationDto(x.BookID, x.Title, x.Avg, true))
                 .ToListAsync();
        }

        return TypedResults.Ok(recs);
    })
.WithTags("Recomandări");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    db.Database.Migrate();
    LibrarySeed.Seed(db);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();            // /openapi/v1.json
    app.MapScalarApiReference(); // /scalar
}

app.UseHttpsRedirection();

var cultureInfo = new System.Globalization.CultureInfo("en-US");
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = cultureInfo;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = cultureInfo;
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

// Rutare convențională
app.MapControllerRoute(
    name: "start",
    pattern: "start",
    defaults: new { controller = "Home", action = "Index" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
