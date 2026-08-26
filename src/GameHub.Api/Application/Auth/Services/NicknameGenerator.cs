namespace GameHub.Application.Auth.Services;

class NicknameGenerator
{
    private static readonly string[] Adjectives = { "Shadow", "Swift", "Neon", "iron", "Ghost", "Quantum", "Frost", "Savage", "Alpha", "Cosmic" };
    private static readonly string[] Nouns = { "Wolf", "Blade", "Rider", "Phoenix", "Viper", "Titan", "Specter", "Knight", "Hunter", "Echo" };
    private static readonly string[] Symbols = { "X", "_", "xX", "O_" };

    /// <summary>
    /// Generates a randomized unique nickname.
    /// </summary>
    public static string GenerateRandomNickname()
    {
        // Random.Shared is recommended in modern C# for thread-safety and simplicity
        int adjIndex = Random.Shared.Next(Adjectives.Length);
        int nounIndex = Random.Shared.Next(Nouns.Length);
        int symIndex = Random.Shared.Next(Symbols.Length);
        int randomNumber = Random.Shared.Next(10, 999);

        // Mix style formats randomly
        int stylePattern = Random.Shared.Next(3);

        return stylePattern switch
        {
            0 => $"{Adjectives[adjIndex]}{Nouns[nounIndex]}{randomNumber}", // Example: NeonViper42
            1 => $"{Symbols[symIndex]}{Adjectives[adjIndex]}_{Nouns[nounIndex]}", // Example: xXSwift_Blade
            _ => $"{Adjectives[adjIndex]}{Nouns[nounIndex]}" // Example: ShadowTitan
        };
    }
}