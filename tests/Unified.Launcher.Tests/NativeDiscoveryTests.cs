#if LOCAL_LIDGREN
using System.Net;
using Lidgren.Network;
using Unified.Launcher.Shared;
using Xunit;

public class NativeDiscoveryTests
{
    [Theory]
    [InlineData("StardewValley")]
    [InlineData("Stardew Unified Vanilla Gateway")]
    public async Task GameLibraryUnderstandsRequestAndResponds(string label)
    {
        var settings=new NetPeerConfiguration("StardewValley") {Port=0, LocalAddress=IPAddress.Loopback};
        settings.EnableMessageType(NetIncomingMessageType.DiscoveryRequest);
        var server=new NetServer(settings);
        server.Start();
        try
        {
            Assert.InRange(server.Port,1,65535);
            var found=LauncherPage.DiscoverAsync(new IPEndPoint(IPAddress.Loopback,server.Port));
            bool responded=false;
            while(!found.IsCompleted && !responded)
            {
                var message=server.ReadMessage();
                if(message==null) {await Task.Delay(5); continue;}
                try
                {
                    if(message.MessageType!=NetIncomingMessageType.DiscoveryRequest) continue;
                    var response=server.CreateMessage();
                    response.Write("1.6.15"); response.Write(label);
                    server.SendDiscoveryResponse(response,message.SenderEndPoint);
                    responded=true;
                }
                finally {server.Recycle(message);}
            }
            var result=await found;
            Assert.True(responded);
            Assert.Equal(new[]{"127.0.0.1"},result);
        }
        finally {server.Shutdown("Launcher discovery check finished.");}
    }
}
#endif
