using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DebtHunt.World
{
    // How players find each other. A game in the same house answers a call, a friend elsewhere types a code.
    // The code opens nothing by itself: the host's router has to agree (UPnP), and only while he plays.
    // Plain .NET on threads of its own, so the game never waits for a router. tools/OnlineTest.cs runs it alone.
    internal static class CampaignOnline
    {
        internal sealed class Game
        {
            public string name,address;
            public ushort port;
            public int players,day,world;
            public bool fits;
            internal int heard;
        }
        internal enum Door { Shut, Asking, Open, Refused }

        const int Call=47771;
        static readonly byte[] Ask=Encoding.ASCII.GetBytes("DEBTHUNT?");
        static readonly byte[] Reply=Encoding.ASCII.GetBytes("DEBTHUNT!");
        internal static Action<string> Log=_=>{};
        internal static IPAddress Only; // Tests stay on their own machine.

        // --- the same house ----------------------------------------------------------------------

        static volatile Socket ear,mouth;
        static volatile byte[] card;
        static volatile Game[] nearby=Array.Empty<Game>();
        static int protocol;

        internal static Game[] Nearby => nearby;

        // The host shows his card. Called again whenever a number on it changes.
        internal static void Show(int rules,string name,int world,ushort port,int players,int day)
        {
            using var m=new MemoryStream();
            using var w=new BinaryWriter(m);
            w.Write(Reply);
            w.Write((byte)rules);
            w.Write(port);
            w.Write(world);
            w.Write((byte)players);
            w.Write((byte)day);
            w.Write(name.Length>24 ? name.Substring(0,24) : name);
            card=m.ToArray();
            if(ear!=null) return;
            try
            {
                var s=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
                s.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.ReuseAddress,true);
                s.Bind(new IPEndPoint(IPAddress.Any,Call));
                ear=s;
                Start("Answers calls",()=>Answer(s));
            }
            catch(SocketException e) { Log("Nobody nearby will see this game: "+e.Message); }
        }

        static void Answer(Socket s)
        {
            var buffer=new byte[64];
            while(ear==s)
                try
                {
                    EndPoint from=new IPEndPoint(IPAddress.Any,0);
                    int n=s.ReceiveFrom(buffer,ref from);
                    var answer=card;
                    if(answer!=null && Starts(buffer,n,Ask) && IsHouse(((IPEndPoint)from).Address)) s.SendTo(answer,from);
                }
                catch(SocketException) { if(ear==s) Thread.Sleep(20); } // Windows reports an asker who has already left.
                catch(ObjectDisposedException) { return; }
        }

        // The lobby calls into the house while its page is open.
        internal static void Search(int rules)
        {
            protocol=rules;
            if(mouth!=null) return;
            try
            {
                var s=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp) {EnableBroadcast=true,ReceiveTimeout=300};
                s.Bind(new IPEndPoint(IPAddress.Any,0));
                mouth=s;
                Start("Calls for games",()=>Listen(s));
            }
            catch(SocketException e) { Log("Cannot look for games: "+e.Message); }
        }

        internal static void StopSearch()
        {
            var s=mouth;
            mouth=null;
            nearby=Array.Empty<Game>();
            s?.Close();
        }

        static void Listen(Socket s)
        {
            var buffer=new byte[256];
            var games=new Dictionary<string,Game>();
            int called=Environment.TickCount-10000;
            while(mouth==s)
            {
                int now=Environment.TickCount;
                try
                {
                    if(now-called>1500)
                    {
                        called=now;
                        foreach(var to in Everyone())
                            try { s.SendTo(Ask,new IPEndPoint(to,Call)); } catch(SocketException) { } // A sleeping adapter is no reason to stop.
                    }
                    EndPoint from=new IPEndPoint(IPAddress.Any,0);
                    int n=s.ReceiveFrom(buffer,ref from);
                    if(Card(buffer,n,((IPEndPoint)from).Address) is Game game)
                    {
                        game.heard=now;
                        // The same game may answer on several addresses of one machine.
                        games[$"{game.name}/{game.world}/{game.port}/{(IPAddress.IsLoopback(((IPEndPoint)from).Address) ? "" : game.address)}"]=game;
                    }
                }
                catch(SocketException) { }
                catch(ObjectDisposedException) { return; }
                foreach(var old in games.Where(g=>now-g.Value.heard>5000).Select(g=>g.Key).ToArray()) games.Remove(old);
                var list=games.Values.Where(g=>!g.address.StartsWith("127.") ||
                    !games.Values.Any(o=>o!=g && o.world==g.world && o.port==g.port && o.name==g.name)).OrderBy(g=>g.name,StringComparer.Ordinal).ToArray();
                if(mouth==s) nearby=list;
            }
        }

        static Game Card(byte[] data,int n,IPAddress from)
        {
            if(!Starts(data,n,Reply) || !IsHouse(from)) return null;
            try
            {
                using var r=new BinaryReader(new MemoryStream(data,Reply.Length,n-Reply.Length));
                var game=new Game {address=from.ToString()};
                game.fits=r.ReadByte()==protocol;
                game.port=r.ReadUInt16();
                game.world=r.ReadInt32();
                game.players=r.ReadByte();
                game.day=r.ReadByte();
                game.name=Regex.Replace(r.ReadString(),@"[\p{C}<>]","").Trim();
                if(game.name.Length>24) game.name=game.name.Substring(0,24);
                return game.port==0 ? null : game;
            }
            catch(Exception) { return null; } // Somebody else on this port, or a torn packet.
        }

        static IEnumerable<IPAddress> Everyone()
        {
            yield return IPAddress.Loopback;
            if(Only!=null) yield break;
            yield return IPAddress.Broadcast;
            var all=new HashSet<IPAddress>();
            try
            {
                foreach(var card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if(card.OperationalStatus!=OperationalStatus.Up) continue;
                    foreach(var a in card.GetIPProperties().UnicastAddresses)
                    {
                        if(a.Address.AddressFamily!=AddressFamily.InterNetwork || IPAddress.IsLoopback(a.Address)) continue;
                        var ip=a.Address.GetAddressBytes();
                        byte[] mask=null;
                        try { mask=a.IPv4Mask?.GetAddressBytes(); } catch(Exception) { } // Not every runtime knows it.
                        if(mask==null || mask.Length!=4 || mask[0]==0) mask=new byte[]{255,255,255,0};
                        for(int i=0;i<4;i++) ip[i]|=(byte)~mask[i];
                        all.Add(new IPAddress(ip));
                    }
                }
            }
            catch(Exception e) { Log("Network cards: "+e.Message); }
            foreach(var a in all) yield return a;
        }

        static bool Starts(byte[] data,int n,byte[] head)
        {
            if(n<head.Length) return false;
            for(int i=0;i<head.Length;i++) if(data[i]!=head[i]) return false;
            return true;
        }

        internal static bool IsHouse(IPAddress a)
        {
            if(a==null) return false;
            if(a.IsIPv4MappedToIPv6) a=a.MapToIPv4();
            if(IPAddress.IsLoopback(a)) return true;
            if(a.AddressFamily!=AddressFamily.InterNetwork) return a.IsIPv6LinkLocal || (a.GetAddressBytes()[0]&0xfe)==0xfc;
            var b=a.GetAddressBytes();
            return b[0]==10 || (b[0]==172 && b[1]>=16 && b[1]<32) || (b[0]==192 && b[1]==168) || (b[0]==169 && b[1]==254) ||
                (b[0]==100 && b[1]>=64 && b[1]<128); // The last one is a provider's shared network and also the common VPNs.
        }
        internal static bool IsHouse(string address) => address=="localhost" || (IPAddress.TryParse(address,out var a) && IsHouse(a));

        // The address friends in the same house may type. Choosing a route sends nothing.
        internal static string House
        {
            get
            {
                try
                {
                    using var s=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
                    s.Connect(new IPEndPoint(new IPAddress(new byte[]{192,0,2,1}),9));
                    return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
                }
                catch(SocketException) { return "127.0.0.1"; }
            }
        }

        // --- the code ---------------------------------------------------------------------------------

        const string Letters="0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        // Typed on a Ukrainian keyboard the letters look the same and are not.
        const string Alike="IiLl|ІіOoОоАаВвЕеКкМмНнРрСсТтХхУуЗз",Meant="11111110000AABBEEKKMMHHPPCCTTXXYY33";

        internal static string Encode(IPAddress address,ushort port,ushort key)
        {
            var b=new byte[9];
            address.GetAddressBytes().CopyTo(b,0);
            b[4]=(byte)(port>>8); b[5]=(byte)port;
            b[6]=(byte)(key>>8); b[7]=(byte)key;
            b[8]=Check(b);
            Stir(b);
            var s=new StringBuilder();
            for(int i=0;i<15;i++)
            {
                int v=0;
                for(int k=0;k<5;k++)
                {
                    int bit=i*5+k;
                    v=v<<1|(bit<72 ? b[bit>>3]>>(7-(bit&7))&1 : 0);
                }
                if(i is 5 or 10) s.Append('-');
                s.Append(Letters[v]);
            }
            return s.ToString();
        }

        static byte Check(byte[] b)
        {
            uint h=2166136261;
            for(int i=0;i<8;i++) h=(h^b[i])*16777619;
            return (byte)(h>>16^h>>24);
        }

        // Neighbours of one provider would otherwise share the first half of their codes.
        static void Stir(byte[] b)
        {
            uint x=b[8]*2654435761u+97;
            for(int i=0;i<8;i++)
            {
                x=x*1664525+1013904223;
                b[i]^=(byte)(x>>24);
            }
        }

        static bool Decode(string text,out string address,out ushort port,out ushort key)
        {
            address=null; port=0; key=0;
            var b=new byte[9];
            int n=0;
            foreach(char raw in text)
            {
                if(raw is '-' or '–' or '—' or ' ') continue;
                int swap=Alike.IndexOf(raw);
                int v=Letters.IndexOf(swap>=0 ? Meant[swap] : char.ToUpperInvariant(raw));
                if(v<0 || n==15) return false;
                for(int k=0;k<5;k++)
                {
                    int bit=n*5+k;
                    if(bit<72) b[bit>>3]|=(byte)((v>>(4-k)&1)<<(7-(bit&7)));
                    else if((v>>(4-k)&1)!=0) return false;
                }
                n++;
            }
            if(n!=15) return false;
            Stir(b);
            if(Check(b)!=b[8]) return false;
            address=new IPAddress(new[]{b[0],b[1],b[2],b[3]}).ToString();
            port=(ushort)(b[4]<<8|b[5]);
            key=(ushort)(b[6]<<8|b[7]);
            return port!=0;
        }

        // What the player typed: a friend's code, an address, or an address with its own port.
        internal static bool Read(string text,ushort usual,out string address,out ushort port,out ushort key)
        {
            text=(text??"").Trim();
            if(Decode(text,out address,out port,out key)) return true;
            address=text;
            port=usual;
            key=0;
            int colon=text.IndexOf(':');
            if(colon>0 && colon==text.LastIndexOf(':'))
            {
                address=text.Substring(0,colon).Trim();
                if(!ushort.TryParse(text.Substring(colon+1),out port) || port==0) return false;
            }
            return address.Length>0 && Uri.CheckHostName(address)!=UriHostNameType.Unknown;
        }

        // --- the router -----------------------------------------------------------------------------------

        internal static volatile bool Welcome; // The host ticked "friends from the internet".
        static volatile Door door;
        static volatile string code="",why="";
        static volatile int turn;
        static ushort key;
        static Uri control;
        static string service;
        static int outside;

        internal static Door State => door;
        internal static string Code => code;
        internal static string Why => why;

        // Strangers need the code. Whoever sits in the same house does not.
        internal static bool Admits(string address,ushort shown) => IsHouse(address) || door!=Door.Open || shown==key;

        internal static void Open(ushort port)
        {
            if(door is Door.Asking or Door.Open) return;
            door=Door.Asking;
            why="";
            code="";
            int mine=Interlocked.Increment(ref turn);
            Start("Asks the router",()=>
            {
                try
                {
                    string problem=Negotiate(port,mine);
                    if(turn!=mine) return;
                    why=problem??"";
                    door=problem==null ? Door.Open : Door.Refused;
                    if(turn!=mine) { door=Door.Shut; return; } // He left in this very moment. The next session has to ask again.
                    // Routers forget. Ask again before they do.
                    for(int minutes=0;problem==null && turn==mine;minutes++)
                    {
                        for(int i=0;i<60 && turn==mine;i++) Thread.Sleep(1000);
                        if(turn==mine && minutes%90==89) Map(outside,port,LocalTo(control));
                    }
                }
                catch(Exception e)
                {
                    Log("Router: "+e);
                    if(turn!=mine) return;
                    why="The router gave no proper answer. Play in the same home network or over a VPN.";
                    door=Door.Refused;
                }
            });
        }

        internal static void Leave()
        {
            StopSearch();
            var s=ear;
            ear=null;
            card=null;
            s?.Close();
            Interlocked.Increment(ref turn);
            var was=door;
            door=Door.Shut;
            code="";
            why="";
            if(was!=Door.Open || control==null) return;
            int port=outside;
            var gone=Start("Closes the router",()=>
            {
                try { Shut(port); }
                catch(Exception e) { Log("The router will forget the port by itself: "+e.Message); }
            });
            gone.Join(1200); // Long enough for a router in the house, short enough for somebody who quits.
        }

        static string Negotiate(ushort port,int mine)
        {
            control=null;
            foreach(var place in Discover(mine))
                if(Describe(place)) break;
            if(turn!=mine) return "";
            if(control==null) return "The router can't open the game by itself (UPnP is off). Play in the same home network or over a VPN.";
            var here=LocalTo(control);
            var seen=Tag(Soap("GetExternalIPAddress",""),"NewExternalIPAddress");
            if(!IPAddress.TryParse(seen,out var address) || address.AddressFamily!=AddressFamily.InterNetwork || address.Equals(IPAddress.Any))
                return "The router doesn't know its own internet address. Check that you are online.";
            if(IsHouse(address))
                return "Your provider hides you behind a shared address, so a code won't work. Let another player host, or play over a VPN.";
            for(int i=0;i<6;i++)
            {
                if(turn!=mine) return "";
                outside=port+i;
                string error=Map(outside,port,here);
                if(error==null)
                {
                    if(turn!=mine) { Shut(outside); return ""; } // He left while the router was thinking.
                    var two=new byte[2];
                    using(var random=RandomNumberGenerator.Create()) random.GetBytes(two);
                    key=(ushort)(two[0]<<8|two[1]);
                    code=Encode(address,(ushort)outside,key);
                    Log($"Friends may come in through port {outside}.");
                    return null;
                }
                if(error!="718") break; // Taken by somebody else in the house.
            }
            return "The router refused to open a port. Allow UPnP in its settings, or play over a VPN.";
        }

        // Null means the port is open, otherwise the router's error number.
        static string Map(int outer,int inner,IPAddress here)
        {
            foreach(int lease in new[]{14400,0}) // Some routers only know "for ever".
                try
                {
                    Soap("AddPortMapping",$"<NewRemoteHost></NewRemoteHost><NewExternalPort>{outer}</NewExternalPort><NewProtocol>UDP</NewProtocol>"+
                        $"<NewInternalPort>{inner}</NewInternalPort><NewInternalClient>{here}</NewInternalClient><NewEnabled>1</NewEnabled>"+
                        $"<NewPortMappingDescription>Debt Hunt</NewPortMappingDescription><NewLeaseDuration>{lease}</NewLeaseDuration>");
                    return null;
                }
                catch(RouterSaysNo no)
                {
                    Log($"Router refused port {outer}, lease {lease}: {no.Message}");
                    if(no.Message!="725" && no.Message!="402" && no.Message!="501") return no.Message;
                }
            return "725";
        }

        static void Shut(int outer) => Soap("DeletePortMapping",
            $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{outer}</NewExternalPort><NewProtocol>UDP</NewProtocol>");

        sealed class RouterSaysNo : Exception { public RouterSaysNo(string number) : base(number) { } }

        static List<Uri> Discover(int mine)
        {
            var places=new List<Uri>();
            using var s=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp) {ReceiveTimeout=250};
            var here=Only??(IPAddress.TryParse(House,out var h) ? h : IPAddress.Any);
            s.Bind(new IPEndPoint(here,0));
            s.SetSocketOption(SocketOptionLevel.IP,SocketOptionName.MulticastTimeToLive,2);
            if(!here.Equals(IPAddress.Any)) s.SetSocketOption(SocketOptionLevel.IP,SocketOptionName.MulticastInterface,here.GetAddressBytes());
            var group=new IPEndPoint(new IPAddress(new byte[]{239,255,255,250}),1900);
            var buffer=new byte[4096];
            int start=Environment.TickCount,sent=0;
            while(Environment.TickCount-start<3200 && turn==mine)
            {
                if(sent<3 && Environment.TickCount-start>=sent*700)
                {
                    sent++;
                    foreach(string what in new[]{"device:InternetGatewayDevice:1","device:InternetGatewayDevice:2","service:WANIPConnection:1","service:WANPPPConnection:1"})
                        s.SendTo(Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\n"+
                            $"ST: urn:schemas-upnp-org:{what}\r\n\r\n"),group);
                }
                try
                {
                    EndPoint from=new IPEndPoint(IPAddress.Any,0);
                    int n=s.ReceiveFrom(buffer,ref from);
                    var m=Regex.Match(Encoding.ASCII.GetString(buffer,0,n),@"^LOCATION:\s*(\S+)",RegexOptions.IgnoreCase|RegexOptions.Multiline);
                    // The description has to come from the machine that answered, and from this house.
                    if(m.Success && Uri.TryCreate(m.Groups[1].Value,UriKind.Absolute,out var uri) && uri.Scheme=="http" &&
                        IPAddress.TryParse(uri.Host,out var host) && host.Equals(((IPEndPoint)from).Address) && IsHouse(host) && !places.Contains(uri))
                    {
                        places.Add(uri);
                        if(places.Count==1) start=Math.Min(start,Environment.TickCount-2300); // One more moment for a second router.
                    }
                }
                catch(SocketException) { }
            }
            return places;
        }

        static bool Describe(Uri place)
        {
            string text;
            try { text=Web(place,null,null); }
            catch(Exception e) { Log($"{place}: {e.Message}"); return false; }
            var home=Tag(text,"URLBase");
            if(!Uri.TryCreate(home,UriKind.Absolute,out var root) || root.Host!=place.Host) root=place;
            foreach(Match m in Regex.Matches(text,@"<service>([\s\S]*?)</service>",RegexOptions.IgnoreCase))
            {
                string kind=Tag(m.Groups[1].Value,"serviceType");
                if(!Regex.IsMatch(kind,@"^urn:schemas-upnp-org:service:WAN(IP|PPP)Connection:\d$")) continue;
                if(!Uri.TryCreate(root,Tag(m.Groups[1].Value,"controlURL"),out var at) || at.Host!=place.Host) continue;
                service=kind;
                control=at;
                return true;
            }
            return false;
        }

        static IPAddress LocalTo(Uri there)
        {
            using var s=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            s.Connect(new IPEndPoint(IPAddress.Parse(there.Host),there.Port));
            return ((IPEndPoint)s.LocalEndPoint).Address;
        }

        static string Soap(string action,string body) => Web(control,$"\"{service}#{action}\"",
            "<?xml version=\"1.0\"?>\r\n<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">"+
            $"<s:Body><u:{action} xmlns:u=\"{service}\">{body}</u:{action}></s:Body></s:Envelope>\r\n");

        static string Web(Uri at,string action,string body)
        {
            var request=(HttpWebRequest)WebRequest.Create(at);
            request.Proxy=null;
            request.KeepAlive=false;
            request.AllowAutoRedirect=false;
            request.Timeout=request.ReadWriteTimeout=4000;
            try
            {
                if(body!=null)
                {
                    var data=Encoding.UTF8.GetBytes(body);
                    request.Method="POST";
                    request.ServicePoint.Expect100Continue=false; // Small routers never answer that.
                    request.ContentType="text/xml; charset=\"utf-8\"";
                    request.Headers["SOAPAction"]=action;
                    request.ContentLength=data.Length;
                    using var to=request.GetRequestStream();
                    to.Write(data,0,data.Length);
                }
                using var answer=request.GetResponse();
                return All(answer);
            }
            catch(WebException e) when(body!=null && e.Response!=null)
            {
                using var answer=e.Response;
                string number=Tag(All(answer),"errorCode");
                throw new RouterSaysNo(number.Length>0 ? number : "501");
            }
        }

        static string All(WebResponse answer)
        {
            using var stream=answer.GetResponseStream();
            var buffer=new byte[1<<18];
            int n=0,got;
            while(n<buffer.Length && (got=stream.Read(buffer,n,buffer.Length-n))>0) n+=got;
            return Encoding.UTF8.GetString(buffer,0,n);
        }

        static string Tag(string text,string name)
        {
            var m=Regex.Match(text,$@"<(?:\w+:)?{name}[^>]*>\s*([^<]*?)\s*</",RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Replace("&amp;","&") : "";
        }

        static Thread Start(string name,ThreadStart work)
        {
            var t=new Thread(()=>
            {
                try { work(); }
                catch(ThreadAbortException) { }
                catch(Exception e) { Log(name+": "+e); }
            }) {IsBackground=true,Name=name};
            t.Start();
            return t;
        }
    }
}
