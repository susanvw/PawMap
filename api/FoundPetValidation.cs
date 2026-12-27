using System.Text.RegularExpressions;

/// <summary>Rules for a new report. The app repeats the contact rules in app/contact.ts.</summary>
public static class FoundPetValidation
{
    public const long MaxPhotoBytes = 10 * 1024 * 1024;
    public const int MaxCommentLength = 500;
    public const int MaxPetNameLength = 50;
    public const int MaxEmailLength = 254;
    public const int MaxPhoneLength = 30;

    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    private static readonly Regex PhoneCharacters = new(@"^[0-9 +\-()]+$", RegexOptions.Compiled);

    public static Dictionary<string, string[]> Validate(
        CreateFoundPetRequest request, out PetSpecies species, out ReportKind kind, out string extension)
    {
        var errors = new Dictionary<string, string[]>();
        extension = "";

        kind = ReportKind.Found;
        if (!string.IsNullOrWhiteSpace(request.Kind) &&
            !EnumNames.TryParse(request.Kind, out kind))
        {
            errors["kind"] = [$"Kind must be one of: {string.Join(", ", Enum.GetNames<ReportKind>())}"];
        }

        if (request.PetName is { } petName && petName.Trim().Length > MaxPetNameLength)
        {
            errors["petName"] = [$"Pet name must be {MaxPetNameLength} characters or fewer."];
        }

        if (!string.IsNullOrWhiteSpace(request.ContactEmail))
        {
            var email = request.ContactEmail.Trim();
            if (email.Length > MaxEmailLength || !EmailPattern.IsMatch(email))
            {
                errors["contactEmail"] = ["Contact email doesn't look like an email address."];
            }
        }

        if (!string.IsNullOrWhiteSpace(request.ContactPhone))
        {
            var phone = request.ContactPhone.Trim();
            var digits = phone.Count(char.IsAsciiDigit);
            if (!PhoneCharacters.IsMatch(phone) || digits < 7 || digits > 20 || phone.Length > MaxPhoneLength)
            {
                errors["contactPhone"] = [$"Contact phone must have 7 to 20 digits, only digits, spaces, +, -, ( and ), and at most {MaxPhoneLength} characters."];
            }
        }

        if (!EnumNames.TryParse(request.Species, out species))
        {
            errors["species"] = [$"Species must be one of: {string.Join(", ", Enum.GetNames<PetSpecies>())}"];
        }

        if (request.Latitude is < -90 or > 90 || double.IsNaN(request.Latitude))
        {
            errors["latitude"] = ["Latitude must be between -90 and 90."];
        }

        if (request.Longitude is < -180 or > 180 || double.IsNaN(request.Longitude))
        {
            errors["longitude"] = ["Longitude must be between -180 and 180."];
        }

        if (request.Comment is { } comment && comment.Trim().Length > MaxCommentLength)
        {
            errors["comment"] = [$"Comment must be {MaxCommentLength} characters or fewer."];
        }

        if (request.Photo.Length == 0)
        {
            errors["photo"] = ["Photo is empty."];
        }
        else if (request.Photo.Length > MaxPhotoBytes)
        {
            errors["photo"] = ["Photo must be 10 MB or smaller."];
        }
        else
        {
            using var content = request.Photo.OpenReadStream();
            var detected = PhotoFormat.IsAllowedType(request.Photo.ContentType) ? PhotoFormat.DetectExtension(content) : null;
            if (detected is null) errors["photo"] = ["Photo must be a JPEG, PNG, WebP or HEIC image."];
            else extension = detected;
        }

        return errors;
    }
}
