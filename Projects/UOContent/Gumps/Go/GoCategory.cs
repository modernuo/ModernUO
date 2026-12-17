using System.Text.Json.Serialization;

namespace Server.Gumps;

public class GoCategory
{
    public GoCategory Parent { get; set; }

    [JsonPropertyName("locations")] public GoLocation[] Locations { get; set; }

    [JsonPropertyName("categories")] public GoCategory[] Categories { get; set; }

    [JsonPropertyName("name")] public string Name { get; set; }

    /// <summary>The sign drawn beside the menu's entry, or 0.</summary>
    [JsonIgnore] public int ItemID { get; set; }
}