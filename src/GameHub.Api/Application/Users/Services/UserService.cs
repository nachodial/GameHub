namespace GameHub.Application.Users.Services;

using System.Security.Claims;
using GameHub.Application.Auth.DTOs;
using GameHub.Application.Common.Interfaces;
using GameHub.Application.Users.Validators;
using GameHub.Domain.Entities;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

public class UserService(AppDbContext context, IFileStorageService fileStorageService, UserManager<Account> userManager, ILogger<UserService> logger)
{
    private readonly AppDbContext _context = context;
    private readonly IFileStorageService _fileStorageService = fileStorageService;
    private readonly UserManager<Account> _userManager = userManager;
    private readonly ILogger<UserService> _logger = logger;

    private const long MaxUploadMegaBytes = 4;
    private const long MaxUploadBytes = MaxUploadMegaBytes * 1024 * 1024;
    private const int MaxSourceDimension = 4096;
    private const int AvatarSize = 250;

    public async Task<IResult> UpdateAvatarAsync(ClaimsPrincipal principal, IFormFile? file, CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
            return Results.BadRequest("No se ha proporcionado ninguna imagen.");
        if (file.Length > MaxUploadBytes)
            return Results.BadRequest($"La imagen supera el tamaño máximo permitido ({MaxUploadMegaBytes}MB).");

        var userId = principal.GetUserId();
        var user = await _context.HubUsers.FindAsync([userId], ct);
        if (user is null)
            return Results.Unauthorized();

        try
        {
            await using var processed = await ProcessAvatarAsync(file, ct);

            var oldAvatar = user.Avatar;
            var avatarUrl = await _fileStorageService.SaveFileAsync(processed, ".webp", "avatars", ct);

            try
            {
                user.Avatar = avatarUrl;
                await _context.SaveChangesAsync(ct);
            }
            catch
            {
                // BD falló: no dejar archivo huérfano
                await _fileStorageService.DeleteFileAsync(avatarUrl, "avatars");
                throw;
            }

            if (!string.IsNullOrEmpty(oldAvatar))
            {
                try
                {
                    await _fileStorageService.DeleteFileAsync(oldAvatar, "avatars");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudo borrar el avatar anterior {Avatar}", oldAvatar);
                }
            }

            return Results.Ok(new { avatarUrl });
        }
        catch (Exception ex) when (ex is InvalidAvatarException or ImageFormatException)
        {
            return Results.BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al actualizar el avatar del usuario {UserId}", userId);
            return Results.StatusCode(500);
        }
    }

    private static async Task<MemoryStream> ProcessAvatarAsync(IFormFile file, CancellationToken ct)
    {
        await using var input = file.OpenReadStream();

        // Solo lee la cabecera: valida formato real y dimensiones sin decodificar todo
        var info = await Image.IdentifyAsync(input, ct);
        var format = info.Metadata.DecodedImageFormat;
        if (format is not (JpegFormat or PngFormat or WebpFormat))
            throw new InvalidAvatarException("Formato no válido. Usá JPG, PNG o WebP.");
        if (info.Width > MaxSourceDimension || info.Height > MaxSourceDimension)
            throw new InvalidAvatarException($"La imagen no puede superar {MaxSourceDimension}px por lado.");

        input.Position = 0;
        using var image = await Image.LoadAsync(input, ct);

        image.Mutate(x => x
            .AutoOrient() // respeta rotación EXIF de celulares
            .Resize(new ResizeOptions { Size = new Size(AvatarSize, AvatarSize), Mode = ResizeMode.Crop }));
        image.Metadata.ExifProfile = null; // privacidad: GPS, modelo de cámara, etc.

        var output = new MemoryStream();
        await image.SaveAsync(output, new WebpEncoder { Quality = 80 }, ct);
        output.Position = 0;

        return output;
    }

    /// <summary>
    /// Actualiza el perfil de un usuario. Solo el propio usuario (o un admin) puede hacerlo.
    /// El email únicamente puede modificarse en cuentas registradas (usuarios con <see cref="Account"/>).
    /// </summary>
    public async Task<IResult> Update(int userId, UpdateUserRequest request, ClaimsPrincipal principal, CancellationToken ct = default)
    {
        if (userId != principal.GetUserId() && !principal.IsAdmin())
            return Results.Forbid();

        var user = await _context.HubUsers
            .Include(u => u.Account)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (user is null)
            return Results.NotFound();

        var nickname = request.Nickname?.Trim();
        var email = request.Email?.Trim();

        if (nickname?.Length == 0)
            return Results.ValidationProblem(FieldError("Nickname", "El nickname no puede estar vacío."));

        if (!string.IsNullOrEmpty(email) && user.Account is null)
            return Results.ValidationProblem(FieldError("Email", "Los invitados deben registrarse para asociar un email."));

        // Unicidad sin distinguir mayúsculas, igual que en el registro.
        if (nickname is not null)
        {
            var nicknameKey = nickname.ToLowerInvariant();
            var nicknameInUse = await _context.HubUsers
                .AnyAsync(u => u.Id != userId && u.Nickname.ToLower() == nicknameKey, ct);

            if (nicknameInUse)
                return Results.Conflict("Ya existe un usuario con ese nickname.");
        }

        if (!string.IsNullOrEmpty(email))
        {
            var normalizedEmail = _userManager.NormalizeEmail(email);
            var emailInUse = await _context.Users
                .AnyAsync(a => a.UserId != userId && a.NormalizedEmail == normalizedEmail, ct);

            if (emailInUse)
                return Results.Conflict("Ya existe una cuenta con ese email.");
        }

        var nicknameChanged = nickname is not null && !string.Equals(user.Nickname, nickname, StringComparison.Ordinal);
        var emailChanged = !string.IsNullOrEmpty(email) && !string.Equals(user.Account?.Email, email, StringComparison.Ordinal);

        if (nicknameChanged || emailChanged)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(ct);
            try
            {
                if (nicknameChanged)
                    user.Nickname = nickname!;

                if (emailChanged)
                {
                    var account = user.Account!;
                    account.Email = email;
                    account.NormalizedEmail = _userManager.NormalizeEmail(email);
                    account.UserName = email;
                    account.NormalizedUserName = _userManager.NormalizeName(email);
                }

                await _context.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync(ct);
                _logger.LogWarning(ex, "Conflicto al actualizar el usuario {UserId}", userId);
                return Results.Conflict("No se pudieron guardar los cambios: los datos ya están en uso.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(ct);
                _logger.LogError(ex, "Error al actualizar el usuario {UserId}", userId);
                return Results.StatusCode(StatusCodes.Status500InternalServerError);
            }
        }

        var roles = await _context.UserRoleAssignments
            .Where(r => r.UserId == user.Id)
            .Select(r => r.Role)
            .ToListAsync(ct);

        return Results.Ok(new UserDto(
            user.Id,
            user.Account?.Email,
            user.Nickname,
            user.Avatar,
            roles.Select(r => r.ToString()).ToList()));
    }

    private static Dictionary<string, string[]> FieldError(string field, string message)
        => new() { [field] = new[] { message } };
}

public sealed class InvalidAvatarException(string message) : Exception(message);
