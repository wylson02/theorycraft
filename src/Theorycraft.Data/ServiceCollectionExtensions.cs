using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Theorycraft.Data;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTheorycraftData(this IServiceCollection services, string connectionString) =>
        services.AddDbContext<TheorycraftDbContext>(options => options.UseNpgsql(connectionString));
}
