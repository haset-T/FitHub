using Microsoft.EntityFrameworkCore;

namespace FitHub.Persistence;

public class FitHubDbContext : DbContext
{
	public FitHubDbContext(DbContextOptions<FitHubDbContext> options)
		: base(options)
	{
	}
}