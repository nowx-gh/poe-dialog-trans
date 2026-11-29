using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace PoeDialogTrans.Match;

/// <summary>Asks the patch server of the game for the current patch version.</summary>
/// <remarks>This request is the only network use of the app. It sends two constant bytes and nothing from the screen.</remarks>
public static partial class PatchCheck
{
    // The patch server of Path of Exile 2. The script build.mjs asks the same server.
    private const string Host = "patch.pathofexile2.com";
    private const int Port = 13060;
    // One time limit for the connection, the request, and the answer together.
    private const int TimeoutMilliseconds = 5000;

    /// <summary>Gets the current patch version of the game.</summary>
    /// <returns>The version, or null when the request failed or the answer contained no version.</returns>
    public static async Task<string?> LatestAsync()
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeoutMilliseconds);
            using var client = new TcpClient();
            await client.ConnectAsync(Host, Port, timeout.Token);

            NetworkStream stream = client.GetStream();
            await stream.WriteAsync(new byte[] { 1, 7 }, timeout.Token);

            var buffer = new byte[512];
            int read = await stream.ReadAsync(buffer, timeout.Token);
            // Without its NUL bytes, the answer contains a URL of the form poecdn.com/<version>/.
            string answer = Encoding.Latin1.GetString(buffer, 0, read).Replace("\0", "");
            System.Text.RegularExpressions.Match match = VersionPattern().Match(answer);
            return match.Success ? match.Groups[1].Value : null;
        }
        catch (Exception e) when (e is SocketException or IOException or OperationCanceledException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"poecdn\.com/([0-9.]+)/")]
    private static partial Regex VersionPattern();
}
