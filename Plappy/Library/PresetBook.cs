namespace Plappy.Library;

/// <summary>
/// Every partner preset there is: the user's own in Plappy, and Instant Edit's, which are only read. No game access: the offline tests compile
/// this file. Framework thread only.
/// </summary>
internal sealed class PresetBook
{
    private const long LookAgain = 2000;

    private readonly string othersPath;
    private IReadOnlyList<PartnerPreset> others = [];
    private DateTime written;
    private long next;

    /// <param name="path">Plappy's own file.</param>
    /// <param name="othersPath">Instant Edit's.</param>
    public PresetBook(string path, string othersPath)
    {
        this.othersPath = othersPath;
        Store = new PartnerPresetStore(path);
        Store.Load();
    }

    public PartnerPresetStore Store { get; }

    public IReadOnlyList<PartnerPreset> Own => Store.Presets;

    /// <summary>Instant Edit's, but for those with the id of one of Plappy's own; read again when its file changed.</summary>
    public IReadOnlyList<PartnerPreset> Others
    {
        get
        {
            var now = Environment.TickCount64;
            if (now >= next)
            {
                next = now + LookAgain;
                // A missing file has a time of its own, and one that can't be asked keeps what was read.
                try
                {
                    if (File.GetLastWriteTimeUtc(othersPath) is var time && time != written)
                        (others, written) = (PartnerPresetStore.ReadOthers(othersPath), time);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
            return [.. others.Where(other => Own.All(own => own.Id != other.Id))];
        }
    }

    public PartnerPreset? Find(Guid id) => Own.FirstOrDefault(preset => preset.Id == id) ?? Others.FirstOrDefault(preset => preset.Id == id);
}
