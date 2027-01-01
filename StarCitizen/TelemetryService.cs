using Grpc.Core;
using Grpc.Net.Client;
using Sc.Game.Telemetry.V1;

namespace StarCitizen
{
    public class TelemetryService
    {
        private GrpcChannel? channel;
        private CancellationTokenSource? cancellation;
        private GameTelemetryService.GameTelemetryServiceClient? client;

        public bool IsConnected { get; private set; }
        public async Task ConnectAsync(Action<ulong> onFrameReceived,
            Action<TelemetryStreamResponse> onTelemetryReceived, Action<string> onStatusChanged, string passphrase)
        {
            try
            {
                channel = GrpcChannel.ForAddress("http://127.0.0.1:2942");
                client = new GameTelemetryService.GameTelemetryServiceClient(channel);

                var headers = new Metadata { { "authorization", $"Bearer {passphrase}" } };

                cancellation = new CancellationTokenSource();
                
                using var stream = client.TelemetryStream(
                    new TelemetryStreamRequest(),
                    headers,
                    cancellationToken: cancellation.Token);
                onStatusChanged("TelemetryStream");


                onStatusChanged("Connecting...");
                while (await stream.ResponseStream.MoveNext(
                    cancellation.Token))
                {
                    var frame = stream.ResponseStream.Current;

                    if (frame.Header != null)
                    {
                        onFrameReceived(frame.Header?.Sequence ?? 0);
                        onTelemetryReceived(frame);

                        if (!IsConnected)
                        {
                            IsConnected = true;
                        }
                    }
                }
            }
            catch (RpcException ex)
            {
                IsConnected = false;

                onStatusChanged($"RPC Error: {ex.Status.Detail}");
            }
            catch (OperationCanceledException)
            {
                IsConnected = false;
                onStatusChanged("Disconnected");
            }
            catch (Exception ex)
            {
                IsConnected = false;
                onStatusChanged($"Error: {ex.Message}");
            }
            finally
            {
                IsConnected = false;

                channel?.Dispose();
                channel = null;
                client = null;
            }

        }
        public void Disconnect()
        {
            cancellation?.Cancel();
        }
    }
}
