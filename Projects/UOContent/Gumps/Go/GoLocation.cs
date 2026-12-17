using System.Text.Json.Serialization;

namespace Server.Gumps;

public class GoLocation
{
    public GoCategory Parent { get; set; }

    [JsonPropertyName("name")] public string Name { get; set; }

    [JsonPropertyName("location")] public Point3D Location { get; set; }

    /// <summary>The shop sign drawn beside a shop's entry, or 0.</summary>
    [JsonIgnore] public int ItemID { get; set; }
}