/// <summary>Form fields of POST /found-pets.</summary>
public class CreateFoundPetRequest
{
    /// <summary>Found (default, for older app builds) or Lost (spec 0012).</summary>
    public string? Kind { get; set; }
    public required string Species { get; set; }
    public string? PetName { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Comment { get; set; }
    public required double Latitude { get; set; }
    public required double Longitude { get; set; }
    public required IFormFile Photo { get; set; }
}
