namespace CaveSurvey.Models;

public class SrtChanges
{
    public List<AddedAnchorPoint> AddedAnchorPoints
    { get; set; } = new();

    public List<DeletedAnchorPoint> DeletedAnchorPoints
    { get; set; } = new();
}