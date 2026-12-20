using System.Text;

// On the UI thread only. Change offsets let a visible journal append in one batch,
// and let a hidden or paused view catch up without retaining every old event.
internal sealed class JournalTail(int limit=96_000)
{
    private readonly StringBuilder body=new();
    private long start;
    internal long End=>start+body.Length;
    internal void Add(string line)
    {
        body.AppendLine(line);
        if(body.Length<=limit)return;
        var remove=body.Length-limit;
        while(remove<body.Length&&body[remove-1]!='\n')remove++;
        body.Remove(0,remove);
        start+=remove;
    }

    internal (bool Replace,string Text,long End) Since(long cursor)
    {
        bool replace=cursor<start||cursor>End;
        int index=replace?0:(int)(cursor-start);
        return (replace,body.ToString(index,body.Length-index),End);
    }
}
