using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Snare.Proxy.Http;

namespace Snare.Proxy;

public sealed class ProxyBackgroundService(
    IOptions<ProxyOptions> options,
    ILogger<ProxyBackgroundService> logger) : BackgroundService
{
   private TcpListener _tcpServer = new TcpListener(IPAddress.Any, 0);

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        IPAddress localAddr = IPAddress.Parse("127.0.0.1");
        this._tcpServer = new TcpListener(localAddr, options.Value.Port);
        return base.StartAsync(cancellationToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _tcpServer.Stop();
        _tcpServer.Dispose();
        return base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Server starting..");
        _tcpServer.Start();
        
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var tcpClient = await _tcpServer.AcceptTcpClientAsync(stoppingToken);

                logger.LogInformation("New connection {0}", tcpClient.Client.RemoteEndPoint);
                _ = HandleClient(tcpClient, stoppingToken);
            }
            catch (OperationCanceledException) { break; }
            catch(Exception ex) {
                logger.LogError(ex, ex.Message);
            }
        }
    }
    

    private async Task HandleClient(TcpClient tcpClient, CancellationToken ct)
    {
        try
        {
            using (tcpClient)
            using (var stream = tcpClient.GetStream())
            {
                await HandleClientRequest(stream, ct);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled error while handling client connection");
        }
    }

    private async Task HandleClientRequest(NetworkStream networkStream, CancellationToken ct)
    {   
        var requestReader = new HttpRequestReader(networkStream, HttpParserLimits.Default);
        var headerResult = await requestReader.ReadHeadAsync(ct);
            switch (headerResult)
            {
                case ReadHeadResult.Parsed parsed:
                    await HandleParsed(parsed, networkStream, requestReader, ct);
                    break;
                case ReadHeadResult.Malformed malformed:
                    await HandleMalformed(malformed.Reason, networkStream, ct);
                    break;
                case ReadHeadResult.ConnectionClosed:
                    return; 
            }
    }

    private async Task HandleParsed(ReadHeadResult.Parsed parsed, NetworkStream clientStream, HttpRequestReader requestReader, CancellationToken ct)
    {
        logger.LogInformation($"Head parsed {parsed.Head.Method} {parsed.Head.Target}");

        try
        {
            var hostPort = parsed.Head.Target switch
            {
                _ when parsed.Head.Target is RequestTarget.Absolute absolute => new { absolute.Host, absolute.Port},
                _ when parsed.Head.Target is RequestTarget.Authority authority => new { authority.Host, authority.Port },
                _ when parsed.Head.Target is RequestTarget.Asterisk => null,
                _ => throw new UnreachableException(),
            };

            using var tcpClient = new TcpClient();
            if(hostPort is null)
            {
                throw new NotSupportedException("only absolute-form for M1");
            }

            await tcpClient.ConnectAsync(hostPort.Host, hostPort.Port, ct);
            logger.LogInformation("Connected to target server {0}", tcpClient.Client.RemoteEndPoint);

            logger.LogInformation($"connected to {tcpClient.Client.RemoteEndPoint}");
            using var serverStream = tcpClient.GetStream();
            await HandleWriting(parsed, clientStream, serverStream, requestReader, ct);

        }
        catch (Exception ex) when (ex is IOException || ex is SocketException)
        {
            logger.LogError(ex, "Socket closed");
            var errorResponse = Encoding.ASCII.GetBytes("HTTP/1.1 502  Bad Gateway\r\n\r\n");
            await clientStream.WriteAsync(errorResponse, 0, errorResponse.Length, ct);
        }

        await Task.CompletedTask;
    }

    private async Task HandleWriting(ReadHeadResult.Parsed parsed, NetworkStream clientStream, NetworkStream serverStream, HttpRequestReader requestReader, CancellationToken ct)
    {
        var framingResult = BodyFramingResolver.Resolve(parsed.Head.Headers);
        if (framingResult is FramingResult.Malformed malformed)
        {
            logger.LogError("Error {0}", malformed);
            var errorResponse = Encoding.ASCII.GetBytes("HTTP/1.1 502  Bad Gateway\r\n\r\n");
            await clientStream.WriteAsync(errorResponse, 0, errorResponse.Length, ct);
            return;
        }

        string rewrittenHead = parsed.Head.Target switch
        {
            RequestTarget.Absolute abs => ReWriteRequest(parsed.Head.Method, abs, parsed.Head.Headers),
            _ => throw new NotSupportedException("only absolute-form for M1")
        };

        logger.LogInformation("Rewritted {0}", rewrittenHead);
        var headBytes = Encoding.ASCII.GetBytes(rewrittenHead);
        await serverStream.WriteAsync(headBytes, ct);

        var resolvedFraming = (FramingResult.Resolved)framingResult;
        using var bodyStream = requestReader.CreateBodyStream(resolvedFraming.Framing, parsed.LeftoverBody);
        await bodyStream.CopyToAsync(serverStream, ct);
        await serverStream.CopyToAsync(clientStream, ct);

        return;
    }

    private async Task HandleMalformed(MalformedReason reason, NetworkStream clientStream, CancellationToken ct)
    {
        var errorResponse = Encoding.ASCII.GetBytes("HTTP/1.1 400  Bad Request\r\n\r\n");
        await clientStream.WriteAsync(errorResponse, 0, errorResponse.Length, ct);
    }

    private string ReWriteRequest(string method, RequestTarget.Absolute absolute, HeaderCollection headers)
    {
        string pathRequest = "/";
        if(absolute.PathAndQuery.Length != 0)
            pathRequest = absolute.PathAndQuery;
        
        var protocolVersion = "HTTP/1.1";

        var delimiter = "\r\n";
        string formattedHeaders = string.Join("", headers.Select(h => $"{delimiter}{h.Name}: {h.Value}"));

        return $"{method} {pathRequest} {protocolVersion}{formattedHeaders}"+delimiter+delimiter;
    }
}