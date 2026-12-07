using System.Buffers;

namespace Server.Gumps;

public abstract class GumpEntry
{
    private Gump _parent;

    public Gump Parent
    {
        get => _parent;
        set
        {
            if (_parent != value)
            {
                _parent?.Entries.Remove(this);
                _parent = value;
                _parent?.Entries.Add(this);
            }
        }
    }

    /// <summary>
    /// Whether the entry draws anything. A gump with no visual entries cannot be closed by the client.
    /// </summary>
    public virtual bool IsVisual => true;

    internal void ClearParent() => _parent = null;

    public abstract void AppendTo(ref SpanWriter writer, ref GumpStringsWriter strings, ref int textEntries, ref int switches);
}
