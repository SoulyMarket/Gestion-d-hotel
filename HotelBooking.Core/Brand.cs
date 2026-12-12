namespace HotelBooking.Core;

/// <summary>
/// Palette et polices communes aux trois sorties (site web, application de bureau, PDF),
/// pour que l'ensemble ressemble à un seul produit.
/// </summary>
public static class Brand
{
    public const string Primary = "#0E3B4A";      // bleu pétrole profond
    public const string PrimaryLight = "#1F6F78"; // turquoise sombre
    public const string Accent = "#B8893B";       // or doux
    public const string Sand = "#F6F1E7";         // fond ivoire
    public const string Ink = "#16252B";          // texte principal
    public const string Muted = "#5E6F75";        // texte secondaire

    public const string HeadingFont = "Cormorant Garamond"; // titres élégants
    public const string BodyFont = "Inter";                 // texte lisible
}
