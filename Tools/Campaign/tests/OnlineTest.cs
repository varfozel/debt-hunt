// Console test of CampaignOnline.cs with a make-believe router on this machine. Nothing leaves the PC.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Net; using System.Net.Sockets; using System.Text; using System.Text.RegularExpressions; using System.Threading;
using DebtHunt.World;
static class T
{
    static int bad; static void Is(bool ok,string what){ Console.WriteLine((ok?"ok   ":"FAIL ")+what); if(!ok) bad++; }
    // --- the router
    static readonly List<string> asked=new(); static string mood="good"; static TcpListener web; static Socket ssdp; static int httpPort;
    static void Router()
    {
        web=new TcpListener(IPAddress.Loopback,0); web.Start(); httpPort=((IPEndPoint)web.LocalEndpoint).Port;
        new Thread(()=>{ while(true){ try{ using var c=web.AcceptTcpClient(); Serve(c.GetStream()); }catch{ return; } } }){IsBackground=true}.Start();
        ssdp=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp); ssdp.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.ReuseAddress,true); ssdp.Bind(new IPEndPoint(IPAddress.Any,1900));
        ssdp.SetSocketOption(SocketOptionLevel.IP,SocketOptionName.AddMembership,new MulticastOption(IPAddress.Parse("239.255.255.250"),IPAddress.Loopback));
        new Thread(()=>{ var b=new byte[2048]; while(true){ try{ EndPoint f=new IPEndPoint(IPAddress.Any,0); int n=ssdp.ReceiveFrom(b,ref f); var t=Encoding.ASCII.GetString(b,0,n);
            if(mood=="silent"||!IPAddress.IsLoopback(((IPEndPoint)f).Address)||!t.Contains("InternetGatewayDevice:1")) continue;
            string where=mood=="liar" ? "http://192.0.2.66/evil.xml" : $"http://127.0.0.1:{httpPort}/root.xml";
            ssdp.SendTo(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nCACHE-CONTROL: max-age=120\r\nLocation: {where}\r\nST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\n\r\n"),f); }catch{ return; } } }){IsBackground=true}.Start();
    }
    static void Serve(NetworkStream s)
    {
        var head=new StringBuilder(); int c; while(!head.ToString().EndsWith("\r\n\r\n")&&(c=s.ReadByte())>=0) head.Append((char)c);
        var len=Regex.Match(head.ToString(),@"Content-Length: (\d+)",RegexOptions.IgnoreCase); var body=new byte[len.Success?int.Parse(len.Groups[1].Value):0]; for(int n=0;n<body.Length;) n+=s.Read(body,n,body.Length-n);
        string b=Encoding.UTF8.GetString(body),answer,status="200 OK";
        if(head.ToString().StartsWith("GET")) answer="<?xml version=\"1.0\"?><root xmlns=\"urn:schemas-upnp-org:device-1-0\"><device><serviceList><service><serviceType>urn:schemas-upnp-org:service:Layer3Forwarding:1</serviceType><controlURL>/l3f</controlURL></service></serviceList><deviceList><device><serviceList><service><serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType><serviceId>x</serviceId><controlURL>/ctl/IPConn</controlURL><SCPDURL>/WANIPCn.xml</SCPDURL></service></serviceList></device></deviceList></device></root>";
        else
        {
            string action=Regex.Match(head.ToString(),"SOAPAction: \"[^#]*#(\\w+)\"",RegexOptions.IgnoreCase).Groups[1].Value,port=Regex.Match(b,"<NewExternalPort>(\\d+)<").Groups[1].Value,lease=Regex.Match(b,"<NewLeaseDuration>(\\d+)<").Groups[1].Value;
            lock(asked) asked.Add($"{action} {port} {lease}".Trim()+(action=="AddPortMapping"?" "+Regex.Match(b,"<NewInternalClient>([^<]*)<").Groups[1].Value+":"+Regex.Match(b,"<NewInternalPort>([^<]*)<").Groups[1].Value:""));
            string no=null; if(action=="AddPortMapping"){ if(mood=="taken"&&port=="7777") no="718"; if(mood=="forever"&&lease!="0") no="725"; if(mood=="never") no="606"; if(mood=="slow") Thread.Sleep(1500); }
            string inner=action=="GetExternalIPAddress" ? $"<NewExternalIPAddress>{(mood=="shared"?"100.72.3.4":"203.0.113.77")}</NewExternalIPAddress>" : "";
            answer=no==null ? $"<?xml version=\"1.0\"?><s:Envelope><s:Body><u:{action}Response>{inner}</u:{action}Response></s:Body></s:Envelope>" : $"<s:Envelope><s:Body><s:Fault><faultcode>s:Client</faultcode><detail><UPnPError><errorCode>{no}</errorCode></UPnPError></detail></s:Fault></s:Body></s:Envelope>";
            if(no!=null) status="500 Internal Server Error";
        }
        var data=Encoding.UTF8.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: text/xml\r\nContent-Length: {Encoding.UTF8.GetByteCount(answer)}\r\nConnection: close\r\n\r\n{answer}"); s.Write(data,0,data.Length); s.Flush();
    }
    static string Take(){ lock(asked){ var t=string.Join(" | ",asked); asked.Clear(); return t; } }
    static bool Wait(Func<bool> f,int ms){ for(int i=0;i<ms/20;i++){ if(f()) return true; Thread.Sleep(20); } return f(); }
    static int Main(string[] a)
    {
        Console.OutputEncoding=new UTF8Encoding(false); Console.WriteLine("runtime "+Environment.Version); CampaignOnline.Only=IPAddress.Loopback; CampaignOnline.Log=s=>Console.WriteLine("     . "+s.Split('\n')[0]);
        // codes
        var rng=new Random(5); bool all=true; int typos=0,caught=0; var some=new List<string>();
        for(int i=0;i<4000;i++)
        {
            var ip=new byte[4]; rng.NextBytes(ip); ushort p=(ushort)rng.Next(1,65536),k=(ushort)rng.Next(65536); var code=CampaignOnline.Encode(new IPAddress(ip),p,k); if(i<3) some.Add(code);
            string typed=i%3==0?code.ToLowerInvariant():i%3==1?code.Replace("-",""):" "+code.Replace('-',' ').Replace('A','А').Replace('B','В').Replace('C','с').Replace('H','Н').Replace('0','O').Replace('1','l').Replace('3','З')+" ";
            all&=CampaignOnline.Read(typed,7777,out var ad,out var po,out var ke)&&ad==new IPAddress(ip).ToString()&&po==p&&ke==k;
            var ch=code.ToCharArray(); int at; do at=rng.Next(ch.Length); while(ch[at]=='-'); char was=ch[at]; ch[at]="0123456789ABCDEFGHJKMNPQRSTVWXYZ"[rng.Next(32)]; if(ch[at]==was) continue; typos++;
            CampaignOnline.Read(new string(ch),7777,out var a2,out _,out _); if(a2==new string(ch)) caught++;
        }
        Is(all,"4000 codes come back whole, also typed small, without dashes, with Cyrillic letters"); Console.WriteLine($"     . codes look like {string.Join("  ",some)}; {100f*caught/typos:F1}% of single typing mistakes noticed"); Is(caught>typos*.97,"typing mistakes are noticed");
        var near=CampaignOnline.Encode(IPAddress.Parse("91.12.33.4"),7777,1); var next=CampaignOnline.Encode(IPAddress.Parse("91.12.33.5"),7777,1); Is(near.Zip(next,(x,y)=>x==y&&x!='-'?1:0).Sum()<6,"neighbours get different codes: "+near+" "+next);
        foreach(var (t,ad,po,ok) in new[]{("192.168.1.5","192.168.1.5",(ushort)7777,true),(" 192.168.1.5:7001 ","192.168.1.5",(ushort)7001,true),("my-pc.local","my-pc.local",(ushort)7777,true),("",null,(ushort)0,false),("a b",null,(ushort)0,false),("1.2.3.4:x",null,(ushort)0,false),("fe80::1","fe80::1",(ushort)7777,true)})
        { bool r=CampaignOnline.Read(t,7777,out var ad2,out var po2,out _); Is(r==ok&&(!ok||ad2==ad&&po2==po),$"reads \"{t}\""); }
        Is(CampaignOnline.IsHouse("192.168.3.4")&&CampaignOnline.IsHouse("::ffff:10.1.2.3")&&CampaignOnline.IsHouse("127.0.0.1")&&!CampaignOnline.IsHouse("8.8.8.8")&&!CampaignOnline.IsHouse("172.32.0.1")&&CampaignOnline.IsHouse("172.31.0.1"),"knows its own house"); Console.WriteLine("     . address in the house "+CampaignOnline.House);
        // the same house
        CampaignOnline.Show(2,"Степан <b>Гук</b>",8651,7777,1,3); CampaignOnline.Search(2); Is(Wait(()=>CampaignOnline.Nearby.Length==1,4000),"a game nearby is found");
        var g=CampaignOnline.Nearby.FirstOrDefault(); Is(g!=null&&g.name=="Степан bГук/b"&&g.world==8651&&g.port==7777&&g.players==1&&g.day==3&&g.fits&&g.address=="127.0.0.1","its card is right: "+g?.name);
        CampaignOnline.Show(3,"Степан",8651,7777,4,4); Is(Wait(()=>CampaignOnline.Nearby.Any(x=>x.players==4&&!x.fits),4000),"a changed card arrives, another version is recognised");
        CampaignOnline.StopSearch(); Is(CampaignOnline.Nearby.Length==0,"stops looking"); CampaignOnline.Leave(); CampaignOnline.Search(2); Thread.Sleep(2500); Is(CampaignOnline.Nearby.Length==0,"a closed game is gone"); CampaignOnline.StopSearch();
        CampaignOnline.Show(2,"Знову",1,7777,1,1); CampaignOnline.Search(2); Is(Wait(()=>CampaignOnline.Nearby.Length==1,4000),"a second session works"); CampaignOnline.Leave();
        // the router
        Router();
        void Ask(string m,CampaignOnline.Door want,string expect,Func<string,bool> check=null)
        {
            mood=m; Take(); int t=Environment.TickCount; CampaignOnline.Open(7777); Wait(()=>CampaignOnline.State!=CampaignOnline.Door.Asking,9000); t=Environment.TickCount-t; var said=Take();
            Is(CampaignOnline.State==want&&said==expect&&(check==null||check(CampaignOnline.Code)),$"router \"{m}\": {CampaignOnline.State} after {t} ms, code [{CampaignOnline.Code}] {CampaignOnline.Why} <{said}>");
        }
        Ask("good",CampaignOnline.Door.Open,"GetExternalIPAddress | AddPortMapping 7777 14400 127.0.0.1:7777",c=>CampaignOnline.Read(c,1,out var ad,out var po,out var k)&&ad=="203.0.113.77"&&po==7777&&CampaignOnline.Admits("8.8.8.8",k)&&!CampaignOnline.Admits("8.8.8.8",(ushort)(k+1))&&CampaignOnline.Admits("192.168.0.7",0));
        CampaignOnline.Leave(); Is(CampaignOnline.State==CampaignOnline.Door.Shut&&Take()=="DeletePortMapping 7777","leaving closes the port");
        Ask("taken",CampaignOnline.Door.Open,"GetExternalIPAddress | AddPortMapping 7777 14400 127.0.0.1:7777 | AddPortMapping 7778 14400 127.0.0.1:7777",c=>CampaignOnline.Read(c,1,out _,out var po,out _)&&po==7778); CampaignOnline.Leave(); Is(Take()=="DeletePortMapping 7778","closes the other port");
        Ask("forever",CampaignOnline.Door.Open,"GetExternalIPAddress | AddPortMapping 7777 14400 127.0.0.1:7777 | AddPortMapping 7777 0 127.0.0.1:7777"); CampaignOnline.Leave(); Take();
        Ask("never",CampaignOnline.Door.Refused,"GetExternalIPAddress | AddPortMapping 7777 14400 127.0.0.1:7777"); CampaignOnline.Leave(); Is(Take()=="","nothing to close");
        Ask("shared",CampaignOnline.Door.Refused,"GetExternalIPAddress"); CampaignOnline.Leave();
        Ask("silent",CampaignOnline.Door.Refused,""); CampaignOnline.Leave();
        Ask("liar",CampaignOnline.Door.Refused,""); CampaignOnline.Leave();
        mood="slow"; Take(); CampaignOnline.Open(7777); Wait(()=>{ lock(asked) return asked.Any(x=>x.StartsWith("Add")); },8000); CampaignOnline.Leave(); Wait(()=>{ lock(asked) return asked.Any(x=>x.StartsWith("Delete")); },9000); Thread.Sleep(300); Is(Take().EndsWith("DeletePortMapping 7777")&&CampaignOnline.State==CampaignOnline.Door.Shut,"leaving in the middle closes the port afterwards");
        Console.WriteLine(bad==0?"online: all checks passed":$"online: {bad} FAILED"); return bad;
    }
}
