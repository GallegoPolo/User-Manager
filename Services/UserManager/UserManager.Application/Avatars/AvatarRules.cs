namespace UserManager.Application.Avatars;

public static class AvatarRules
{
    public const long MaxUploadBytes = 2 * 1024 * 1024;
    public const int MaxInputDimension = 4096;
    public const int MaxOutputDimension = 512;
    public const string FileField = "file";

    public const string Missing = "Escolha uma imagem.";
    public const string TooLarge = "A imagem deve ter no máximo 2 MB.";
    public const string UnsupportedFormat = "Envie uma imagem PNG, JPEG ou WebP.";
    public const string DimensionsTooLarge = "A imagem deve ter no máximo 4096 × 4096 pixels.";
}
