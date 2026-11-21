namespace PhotoOneDrive.Core.Models;

/// <summary>
/// Enriched photo metadata loaded from OneDrive API and file properties.
/// </summary>
public class PhotoMetadata
{
    /// <summary>
    /// Whether Graph-enriched metadata has been loaded and merged.
    /// </summary>
    public bool IsGraphMetadataLoaded { get; set; }

    /// <summary>
    /// Last successful Graph metadata refresh timestamp (UTC).
    /// </summary>
    public DateTime? GraphMetadataLastRefreshedUtc { get; set; }

    /// <summary>
    /// Metadata source marker, used as a placeholder before Graph integration.
    /// </summary>
    public string? GraphMetadataSource { get; set; }

    /// <summary>
    /// Auto-detected tags from OneDrive photo analysis.
    /// </summary>
    public List<Tag> Tags { get; set; } = [];

    /// <summary>
    /// Detected people in the photo with bounding box coordinates.
    /// </summary>
    public List<DetectedEntity> DetectedEntities { get; set; } = [];

    /// <summary>
    /// Geographic location where the photo was taken.
    /// </summary>
    public Location? Location { get; set; }

    /// <summary>
    /// Image properties: dimensions, aspect ratio, crop regions.
    /// </summary>
    public ImageProperties? Image { get; set; }

    /// <summary>
    /// Photo properties: camera make/model, exposure, ISO, orientation, etc.
    /// </summary>
    public PhotoProperties? Photo { get; set; }

    /// <summary>
    /// User-provided description of the photo.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Change tag for detecting updates.
    /// </summary>
    public string? CTag { get; set; }
}

/// <summary>
/// Auto-detected tag from OneDrive photo analysis.
/// </summary>
public class Tag
{
    /// <summary>
    /// Display name of the tag (e.g., "Outdoor", "Person").
    /// </summary>
    public string LocalizedName { get; set; } = string.Empty;

    /// <summary>
    /// System name of the tag.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Source of the tag (e.g., "ObjectDetectors", "ObjectDetectorsUICategory").
    /// </summary>
    public string Source { get; set; } = string.Empty;
}

/// <summary>
/// Detected entity (person) in the photo.
/// </summary>
public class DetectedEntity
{
    /// <summary>
    /// Unique identifier for this detection.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Bounding box coordinates.
    /// </summary>
    public BoundingBox BoundingBox { get; set; } = new();

    /// <summary>
    /// Recognized entity information (person identity, if available).
    /// </summary>
    public RecognizedEntity? RecognizedEntity { get; set; }
}

/// <summary>
/// Bounding box coordinates for detected entity.
/// </summary>
public class BoundingBox
{
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}

/// <summary>
/// Recognized entity information.
/// </summary>
public class RecognizedEntity
{
    /// <summary>
    /// Entity identity information.
    /// </summary>
    public EntityIdentity? Identity { get; set; }
}

/// <summary>
/// Entity identity details.
/// </summary>
public class EntityIdentity
{
    /// <summary>
    /// User information if entity is a recognized person.
    /// </summary>
    public User? User { get; set; }
}

/// <summary>
/// User information.
/// </summary>
public class User
{
    /// <summary>
    /// Display name of the user/person.
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;
}

/// <summary>
/// Geographic location where photo was taken.
/// </summary>
public class Location
{
    /// <summary>
    /// Display name of the location.
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Address components.
    /// </summary>
    public Address? Address { get; set; }

    /// <summary>
    /// Geographic coordinates.
    /// </summary>
    public Coordinates? Coordinates { get; set; }
}

/// <summary>
/// Address components.
/// </summary>
public class Address
{
    public string? CountryOrRegion { get; set; }
    public string? State { get; set; }
    public string? Locality { get; set; }
    public string? PostalCode { get; set; }
}

/// <summary>
/// Geographic coordinates.
/// </summary>
public class Coordinates
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double? Altitude { get; set; }
}

/// <summary>
/// Image properties.
/// </summary>
public class ImageProperties
{
    public int Width { get; set; }
    public int Height { get; set; }
    public List<CropRegion> CropRegions { get; set; } = [];
}

/// <summary>
/// Suggested crop region for image.
/// </summary>
public class CropRegion
{
    public string AspectRatio { get; set; } = string.Empty;
    public double BoundingBoxWidth { get; set; }
    public double BoundingBoxHeight { get; set; }
    public double BoundingBoxX { get; set; }
    public double BoundingBoxY { get; set; }
}

/// <summary>
/// Photo-specific properties from EXIF data.
/// </summary>
public class PhotoProperties
{
    public string? CameraMake { get; set; }
    public string? CameraModel { get; set; }
    public double FocalLength { get; set; }
    public double FNumber { get; set; }
    public int IsoSpeed { get; set; }
    public string? Orientation { get; set; }
    public DateTime? TakenDateTime { get; set; }
}
