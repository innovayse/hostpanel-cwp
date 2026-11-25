using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

/// <summary>
/// The stand-in for a panel server, at the HTTP boundary: answers by path from a script and records every request. The
/// last reply scripted for a path repeats, so a script can say "the first call succeeds, every later one is refused".
/// A path with no script answers 404.
/// </summary>
public sealed class StubPanelHandler : HttpMessageHandler
{
    /// <summary>The scripted replies by path.</summary>
    private readonly Dictionary<string, Queue<StubReply>> _replies = new(StringComparer.Ordinal);

    /// <summary>The requests received, in order.</summary>
    private readonly List<RecordedRequest> _requests = [];

    /// <summary>Gets the requests received, in order.</summary>
    public IReadOnlyList<RecordedRequest> Requests => _requests;

    /// <summary>Scripts the replies for a path, replacing an earlier script for it.</summary>
    /// <param name="path">The path of the endpoint.</param>
    /// <param name="replies">The replies in order; the last one repeats.</param>
    public void Script(string path, params StubReply[] replies)
    {
        _replies[path] = new Queue<StubReply>(replies);
    }

    /// <summary>
    /// Scripts the replies for one action of a path, replacing an earlier script for it. The panel serves several actions on
    /// one path, and a script for an action wins over the script of the whole path.
    /// </summary>
    /// <param name="path">The path of the endpoint.</param>
    /// <param name="action">The value of the <c>action</c> field the replies answer.</param>
    /// <param name="replies">The replies in order; the last one repeats.</param>
    public void Script(string path, string action, params StubReply[] replies)
    {
        _replies[ActionKey(path, action)] = new Queue<StubReply>(replies);
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await AnswerAsync(request, cancellationToken);

        // The host's transport names the request on the answer, and the plugin checks it.
        response.RequestMessage = request;
        return response;
    }

    /// <summary>Records a request and answers it from the script.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The scripted answer, or 404 when the path has no script.</returns>
    private async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var recorded = new RecordedRequest(uri.ToString(), uri.AbsolutePath, body);
        _requests.Add(recorded);

        var queue = FindScript(recorded);
        if (queue is null)
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        var reply = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        if (reply.Unreachable)
        {
            throw new HttpRequestException("The stand-in server is down.");
        }

        return new HttpResponseMessage(reply.Status)
        {
            Content = new StringContent(reply.Body, Encoding.UTF8, reply.MediaType),
        };
    }

    /// <summary>Finds the script that answers a request: the one for its action, otherwise the one for its path.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The queue of replies, or <see langword="null"/> when nothing is scripted for the request.</returns>
    private Queue<StubReply>? FindScript(RecordedRequest request)
    {
        if (request.Form.TryGetValue("action", out var action) && _replies.TryGetValue(ActionKey(request.Path, action), out var byAction))
        {
            return byAction;
        }

        return _replies.TryGetValue(request.Path, out var byPath) ? byPath : null;
    }

    /// <summary>Builds the key a script for one action of a path is kept under.</summary>
    /// <param name="path">The path of the endpoint.</param>
    /// <param name="action">The value of the <c>action</c> field.</param>
    /// <returns>The key; it holds a character no path can.</returns>
    private static string ActionKey(string path, string action)
    {
        return $"{path}#{action}";
    }
}
