using System.Runtime.InteropServices;
using System.Text;

namespace PoeDialogTrans.Logging;

/// <summary>The log of the app: the last lines in memory, which also go to a console when there is one.</summary>
/// <remarks>The app has no console window of its own. All status text goes through <see cref="Write"/>.</remarks>
public static class AppLog
{
    private const int MaxLines = 2000;
    // ATTACH_PARENT_PROCESS from the Windows headers.
    private const int AttachParentProcess = -1;

    private static readonly object Gate = new();
    private static readonly List<string> Lines = [];

    /// <summary>Occurs after each new line, on the thread that called <see cref="Write"/>.</summary>
    public static event Action<string>? Added;

    /// <summary>Connects the output to the console of the parent process, so that a start from a terminal shows the log lines.</summary>
    public static void AttachParentConsole()
    {
        AttachConsole(AttachParentProcess);
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Adds a line to the log, and deletes the oldest lines when there are more than MaxLines.</summary>
    /// <param name="line">The text of the line. The default is an empty line.</param>
    public static void Write(string line = "")
    {
        lock (Gate)
        {
            Lines.Add(line);
            if (Lines.Count > MaxLines)
            {
                Lines.RemoveRange(0, Lines.Count - MaxLines);
            }
        }

        try
        {
            Console.WriteLine(line);
        }
        catch (IOException)
        {
        }

        Added?.Invoke(line);
    }

    /// <summary>Returns all lines in memory as one text, with a line break after each line.</summary>
    public static string Snapshot()
    {
        lock (Gate)
        {
            return Lines.Count == 0 ? "" : string.Join(Environment.NewLine, Lines) + Environment.NewLine;
        }
    }

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);
}
