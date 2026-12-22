using System.Diagnostics;
using System.Text.Json;
using ERP.Business;
using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;
internal static class PerformanceChecks
{
    public static async Task Run(string connection)
    {
        var tenant = new Tenant(Guid.NewGuid());
        ErpDbContext Open() => new(new DbContextOptionsBuilder<ErpDbContext>().UseSqlServer(connection).Options, tenant);
        await using (var db = Open())
        {
            db.Products.AddRange(Enumerable.Range(0, 5000)
                .Select(i => new Product
                {
                    Code = $"PERF-{i:D6}",
                    Name = "Synthetic performance product",
                    Unit = "EA",
                    CriticalStock = i % 10
                }));
            db.Accounts.AddRange(Enumerable.Range(0, 2000)
                .Select(i => new Account { Code = $"PERF-A-{i:D6}", Name = "Synthetic account" }));
            await db.SaveChangesAsync();
        }
        var times = new double[160];
        await Parallel.ForEachAsync(Enumerable.Range(0, times.Length), new ParallelOptions { MaxDegreeOfParallelism = 8 }, async (i, ct) =>
        {
            await using var db = Open();
            var s = new QueryService(db);
            var watch = Stopwatch.StartNew();
            if (i % 2 == 0)
            {
                var page = await s.Products(new(Page: i % 10 + 1, PageSize: 50, Search: "PERF", Sort: "code"), ct);
                if (page.TotalCount != 5000 || page.Items.Count != 50)
                    throw new Exception("Product paging lost records");
            }
            else
            {
                var page = await s.Accounts(new(Page: i % 10 + 1, PageSize: 50, Search: "PERF", Sort: "code"), ct);
                if (page.TotalCount != 2000 || page.Items.Count != 50)
                    throw new Exception("Account paging lost records");
            }
            times[i] = watch.Elapsed.TotalMilliseconds;
        });
        Array.Sort(times);
        if (times[^1] > 30000)
            throw new Exception("A local read exceeded the 30 second safety budget.");
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        var output = Path.Combine(root, ".local", "performance-last.json");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        await File.WriteAllTextAsync(output,
            JsonSerializer.Serialize(new
            {
                source = "synthetic local workload",
                atUtc = DateTimeOffset.UtcNow,
                products = 5000,
                accounts = 2000,
                requests = times.Length,
                concurrency = 8,
                p50Ms = times[80],
                p95Ms = times[152],
                maxMs = times[^1],
                passed = true,
                limitations = "LocalDB/application read benchmark; not a production capacity or HTTP latency guarantee."
            },
            new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"SUCCESS: local read performance p50={times[80]:F2}ms p95={times[152]:F2}ms, 160 reads at concurrency 8; report {output}");
    }

    private sealed record Tenant(Guid TenantId) : ICurrentTenant { public Guid? UserId => null; }
}
