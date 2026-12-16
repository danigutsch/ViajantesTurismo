namespace ViajantesTurismo.Management.Web.Services;

/// <summary>
/// Maps what customer records and imported files write as a nationality, common demonyms and other common country names, to the
/// English country name of the country list.
/// </summary>
internal static class NationalityDemonyms
{
    private static readonly Dictionary<string, string> DemonymToCountryName = new(StringComparer.OrdinalIgnoreCase)
    {
        { "Brazilian", "Brazil" },
        { "American", "United States" },
        { "British", "United Kingdom" },
        { "German", "Germany" },
        { "French", "France" },
        { "Italian", "Italy" },
        { "Spanish", "Spain" },
        { "Portuguese", "Portugal" },
        { "Canadian", "Canada" },
        { "Mexican", "Mexico" },
        { "Aland", "Åland Islands" },
        { "Bonaire", "Caribbean Netherlands" },
        { "Curacao", "Curaçao" },
        { "Czech Republic", "Czechia" },
        { "Democratic Republic of the Congo", "Congo - Kinshasa" },
        { "East Timor", "Timor-Leste" },
        { "French Southern Territories", "French Southern and Antarctic Lands" },
        { "Hong Kong", "Hong Kong SAR China" },
        { "Ivory Coast", "Côte d'Ivoire" },
        { "Macao", "Macao SAR China" },
        { "Palestine", "Palestinian Territories" },
        { "Republic of the Congo", "Congo - Brazzaville" },
        { "Reunion", "Réunion" },
        { "Saint Barthelemy", "Saint Barthélemy" },
        { "Saint Helena", "Saint Helena, Ascension and Tristan da Cunha" },
        { "Sao Tome and Principe", "São Tomé and Príncipe" },
        { "South Georgia and the South Sandwich Islands", "South Georgia and South Sandwich Islands" },
        { "Turkey", "Türkiye" },
        { "U.S. Minor Outlying Islands", "U.S. Outlying Islands" }
    };

    /// <summary>Returns the country name for a known other spelling, such as Brazil for Brazilian, and any other text unchanged.</summary>
    /// <param name="nationality">The stored nationality text.</param>
    /// <returns>The country name, or the text itself when it is not a known spelling.</returns>
    public static string Normalize(string? nationality)
    {
        if (string.IsNullOrEmpty(nationality))
        {
            return nationality ?? string.Empty;
        }

        return DemonymToCountryName.GetValueOrDefault(nationality, nationality);
    }
}
