namespace HotelBooking.Core;

/// <summary>
/// Palette et polices communes aux trois sorties (site web, application de bureau, PDF),
/// pour que l'ensemble ressemble Ã  un seul produit.
/// </summary>
public static class Brand
{
    public const string Primary = "#0E3B4A";      // bleu pÃ©trole profond
    public const string PrimaryLight = "#1F6F78"; // turquoise sombre
    public const string Accent = "#B8893B";       // or doux (décoration, fonds)
    public const string AccentText = "#7A5818";   // or foncé : texte lisible (contraste > 4,5:1)
    public const string Sand = "#F6F1E7";         // fond ivoire
    public const string Ink = "#16252B";          // texte principal
    public const string Muted = "#5E6F75";        // texte secondaire

    public const string HeadingFont = "Cormorant Garamond"; // titres Ã©lÃ©gants
    public const string BodyFont = "Karla";                 // texte lisible
}

