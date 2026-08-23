using Microsoft.EntityFrameworkCore;

public class ConfigurationService
{
    private readonly AppDbContext _context;

    public ConfigurationService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IResult> Index()
    {
        return Results.Ok();
    }

    public async Task<IResult> show(int configId)
    {
        return Results.Ok();
    }

    public async Task<IResult> Create(...)
    {
        return Results.Ok();
    }

    public async Task<IResult> Update(...)
    {
        return Results.Ok();
    }

    public async Task<IResult> Replace(...)
    {
        return Results.Ok();
    }

    public async Task<IResult> Delete(int configId)
    {
        return Results.Ok();
    }
}