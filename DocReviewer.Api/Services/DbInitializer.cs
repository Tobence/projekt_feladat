using DocReviewer.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DocReviewer.Api.Services;

public class DbInitializer
{
    private readonly AppDbContext _context;

    public DbInitializer(AppDbContext context)
    {
        _context = context;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _context.Database.MigrateAsync(cancellationToken);

        var hasControls = await _context.Nis2Controls
            .AnyAsync(cancellationToken);

        if (!hasControls)
        {
            _context.Nis2Controls.AddRange(Nis2Catalog.GetDefaultControls());
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
