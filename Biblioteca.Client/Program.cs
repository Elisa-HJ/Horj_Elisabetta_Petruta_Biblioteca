// Client consola pentru serviciul gRPC al Bibliotecii
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using BibliotecaGrpc;
using Grpc.Core;
using Grpc.Net.Client;

Console.OutputEncoding = Encoding.UTF8;

// Adresa HTTPS a aplicatiei Biblioteca (Properties/launchSettings.json, profilul https).
// gRPC are nevoie de HTTP/2: folositi adresa https, nu pe cea http.
const string Address = "https://localhost:7018";
const int ReaderId = 5;         // cititorul folosit la unary și server streaming
const int TestReaderId = 900;   // cititor de test pentru client streaming (nu strică datele cititorului 5)

using var channel = GrpcChannel.ForAddress(Address);
var client = new Recommender.RecommenderClient(channel);

// *PROIECT* - Client HTTP folosit pentru C1
using var httpClient = new HttpClient { BaseAddress = new Uri(Address) };

while (true)
{
    Console.WriteLine();
    Console.WriteLine("1 Unary · 2 Server streaming · 3 Client streaming · 4 Benchmark REST vs gRPC · 0 Ieșire");
    Console.Write("> ");
    var choice = Console.ReadLine();
    try
    {
        switch (choice)
        {
            case "1": await Unary(); break;
            case "2": await ServerStreaming(); break;
            case "3": await ClientStreaming(); break;
            case "4": await RunBenchmarkMenu(); break;
            case "0": return;
        }
    }
    catch (RpcException ex)
    {
        Console.WriteLine($"RpcException: {ex.StatusCode} · {ex.Status.Detail}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Eroare: {ex.Message}");
    }
}

async Task Unary()
{
    var reply = await client.RecommendAsync(new RecommendRequest { ReaderId = ReaderId, Top = 3 });
    foreach (var b in reply.Books)
        Console.WriteLine($"{b.BookId,3}  {b.Title,-40} {b.Score,5:0.00} {b.Label} {(b.Fallback ? "(rezervă)" : "")}");
}

async Task ServerStreaming()
{
    using var call = client.StreamRecommendations(new RecommendRequest { ReaderId = ReaderId });
    await foreach (var b in call.ResponseStream.ReadAllAsync())
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {b.Title,-40} {b.Score,5:0.00}");
}

async Task ClientStreaming()
{
    // Fișa 6, Misiunea 2: modificați lista ca să testați o carte inexistentă (BookId = 999)
    int me = TestReaderId;
    var ratings = new[] { (3, 5), (12, 4), (25, 2), (7, 9) };   // (7, 9): o notă în afara intervalului 1–5

    using var call = client.RateBooks();
    foreach (var (book, stars) in ratings)
        await call.RequestStream.WriteAsync(
            new RatingInput { ReaderId = me, BookId = book, Stars = stars });
    await call.RequestStream.CompleteAsync();

    RateSummary s = await call.ResponseAsync;
    Console.WriteLine($"Salvate: {s.Saved} · Respinse: {s.Rejected} · Media: {s.Average:0.00}");
}

// *PROIECT* - La ce volum devine gRPC mai rapid decât REST + JSON?
async Task RunBenchmarkMenu()
{
    var allBooks = LoadBooksFromCsv("carti_10000.csv");
    if (allBooks.Count == 0)
    {
        Console.WriteLine("Nu s-au putut încărca cărțile din carti_10000.csv.");
        return;
    }

    Console.WriteLine($"S-au încărcat {allBooks.Count} cărți din CSV.");
    Console.WriteLine("Alege volumul de test (10, 100, 1000, 10000) sau scrie 'toate' pentru tabelul complet:");
    Console.Write("> ");
    var input = Console.ReadLine()?.Trim().ToLower();

    int[] volumes = input switch
    {
        "10" => [10],
        "100" => [100],
        "1000" => [1000],
        "10000" => [10000],
        "toate" or "" => [10, 100, 1000, 10000],
        _ => int.TryParse(input, out int custom) && custom > 0 && custom <= allBooks.Count ? [custom] : []
    };

    if (volumes.Length == 0)
    {
        Console.WriteLine("Volum invalid.");
        return;
    }

    //warm-up
    var warmupSample = allBooks.Take(5).ToList();
    await MeasureRestJson(warmupSample);
    await MeasureGrpcStreaming(warmupSample, useGzip: false);

    Console.WriteLine();
    Console.WriteLine($"{"Volum",-8} | {"Configurație",-32} | {"Timp (ms)",10} | {"Dimensiune (octeți)",20}");
    Console.WriteLine(new string('-', 78));

    foreach (var vol in volumes)
    {
        var subset = allBooks.Take(vol).ToList();

        var (restMs, restBytes) = await MeasureRestJson(subset);
        Console.WriteLine($"{vol,-8} | {"C1: REST + JSON",-32} | {restMs,10:F2} | {restBytes,20:N0}");

        var (grpcMs, grpcBytes) = await MeasureGrpcStreaming(subset, useGzip: false);
        Console.WriteLine($"{vol,-8} | {"C2: gRPC Client Streaming",-32} | {grpcMs,10:F2} | {grpcBytes,20:N0}");

        var (gzipMs, gzipBytes) = await MeasureGrpcStreaming(subset, useGzip: true);
        Console.WriteLine($"{vol,-8} | {"C3: gRPC Client Streaming + Gzip",-32} | {gzipMs,10:F2} | {gzipBytes,20:N0}");

        Console.WriteLine(new string('-', 78));
    }
}

// Măsurare C1: REST + JSON 
async Task<(double ms, long bytes)> MeasureRestJson(List<CatalogBookDto> books)
{
    var sw = Stopwatch.StartNew();

    var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(books);
    using var content = new ByteArrayContent(jsonBytes);
    content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");

    var response = await httpClient.PostAsync("/api/v2/books/import-benchmark", content);
    response.EnsureSuccessStatusCode();
    await response.Content.ReadAsStringAsync();

    sw.Stop();
    return (sw.Elapsed.TotalMilliseconds, jsonBytes.LongLength);
}

// Măsurare C2 - gRPC Client Streaming
// Măsurare C3 - gRPC Client Streaming cu compresie Gzip
async Task<(double ms, long bytes)> MeasureGrpcStreaming(List<CatalogBookDto> books, bool useGzip)
{
    var protoItems = books.Select(b => new CatalogBookItem
    {
        Title = b.Title,
        AuthorFirstName = b.AuthorFirstName,
        AuthorLastName = b.AuthorLastName,
        Genre = b.Genre,
        Price = b.Price,
        Year = b.Year,
        Description = b.Description
    }).ToList();

    var headers = new Metadata();
    if (useGzip)
    {
        headers.Add("grpc-internal-encoding-request", "gzip");
    }

    var sw = Stopwatch.StartNew();

    using var call = client.ImportBooks(headers);
    foreach (var item in protoItems)
    {
        await call.RequestStream.WriteAsync(item);
    }
    await call.RequestStream.CompleteAsync();
    var summary = await call.ResponseAsync;

    sw.Stop();
    return (sw.Elapsed.TotalMilliseconds, summary.TotalProtoBytes);
}

List<CatalogBookDto> LoadBooksFromCsv(string path)
{
    var list = new List<CatalogBookDto>();
    if (!File.Exists(path)) return list;

    foreach (var line in File.ReadLines(path, Encoding.UTF8).Skip(1))
    {
        if (string.IsNullOrWhiteSpace(line)) continue;

        int firstQuote = line.IndexOf('"');
        string leftPart = firstQuote > 0 ? line[..(firstQuote - 1)] : line;
        string desc = firstQuote > 0 ? line[firstQuote..].Trim('"') : "";

        var cols = leftPart.Split(',');
        if (cols.Length >= 6)
        {
            list.Add(new CatalogBookDto(
                Title: cols[0],
                AuthorFirstName: cols[1],
                AuthorLastName: cols[2],
                Genre: cols[3],
                Price: double.TryParse(cols[4], NumberStyles.Any, CultureInfo.InvariantCulture, out var p) ? p : 0,
                Year: int.TryParse(cols[5], out var y) ? y : 2000,
                Description: desc
            ));
        }
    }
    return list;
}

public record CatalogBookDto(
    string Title, string AuthorFirstName, string AuthorLastName,
    string Genre, double Price, int Year, string Description);