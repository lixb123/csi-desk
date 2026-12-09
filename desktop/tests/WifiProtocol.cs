// Run against the packaged EXE with scripted Improv serial replies and a virtual clock.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;

class WifiProtocol {
    static Type serial;
    static byte[] Frame(byte type,params byte[] data){
        var f=new List<byte>(Encoding.ASCII.GetBytes("IMPROV"));f.AddRange(new byte[]{1,type,(byte)data.Length});f.AddRange(data);
        f.Add((byte)(f.Sum(x=>(int)x)&255));f.Add(10);return f.ToArray();
    }
    static byte[] Url(byte cmd,string value){
        var text=Encoding.UTF8.GetBytes(value);return Frame(4,new byte[]{cmd,(byte)(text.Length+1),(byte)text.Length}.Concat(text).ToArray());
    }
    static void Verify(bool ok){if(!ok)throw new Exception("Unexpected protocol behavior");}
    static void Scenario(string mode,string expected){
        var q=new Queue<byte>();long t=0;int settings=0,reports=0;var cts=new CancellationTokenSource();
        var request=(byte[])serial.GetMethod("WifiRequest").Invoke(null,new object[]{"测试 A","example-only"});
        var wire=new List<byte>{1,22,8};wire.AddRange(Encoding.UTF8.GetBytes("测试 A"));wire.Add(12);wire.AddRange(Encoding.ASCII.GetBytes("example-only"));
        Verify(request.SequenceEqual(Frame(3,wire.ToArray())));
        Action<byte[]> queue=bytes=>{foreach(byte b in bytes)q.Enqueue(b);};
        Action<byte[]> send=bytes=>{
            if(bytes[9]==2){
                if(settings==0 && mode!="silent")queue(Frame(1,mode=="locked"?(byte)1:(byte)4));
                else if(settings>0 && mode=="poll"){
                    queue(Frame(1,4));queue(Url(2,"http://192.168.1.25"));
                }return;
            }
            Verify(bytes.SequenceEqual(request));settings++;
            queue(Url(2,"http://192.168.1.99")); // late URL from the preceding connection
            if(mode=="cancel"){cts.Cancel();return;}
            if(mode=="stale")return;
            queue(Frame(1,3));
            if(mode=="fail"){queue(Frame(2,3));queue(Frame(1,4));return;}
            if(mode=="poll")return;
            queue(Frame(1,4));
            if(mode=="direct")queue(Url(1,"https://espectre.dev/?target=192.168.1.25%3A62587"));
        };
        Func<byte[],int> read=b=>{
            t+=20;if(q.Count==0){t+=100;throw new TimeoutException();}
            int n=Math.Min(5,q.Count);for(int i=0;i<n;i++)b[i]=q.Dequeue();return n;
        };
        string actual;
        try{
            actual=(string)serial.GetMethod("Exchange",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,
                new object[]{request,cts.Token,(Action)(()=>reports++),send,read,(Action)q.Clear,(Func<long>)(()=>t)});
        }catch(TargetInvocationException e){actual=e.InnerException is OperationCanceledException?"cancelled":e.InnerException.Message;}
        Verify(actual==expected && settings==(mode=="silent"||mode=="locked"?0:1) && reports==settings);
        Console.WriteLine("PASS "+mode);
    }
    static void Main(string[] args){
        var exe=Assembly.LoadFrom(args[0]);exe.GetType("DesktopApp").GetMethod("Prepare",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null);
        serial=exe.GetType("SerialDiscovery");
        Scenario("direct","192.168.1.25:62587");Scenario("poll","192.168.1.25");Scenario("fail","improv3");
        Scenario("no URL",null);Scenario("stale","joinTimeout");Scenario("silent","noReply");Scenario("locked","improv4");Scenario("cancel","cancelled");
        var open=(byte[])serial.GetMethod("WifiRequest").Invoke(null,new object[]{"Open",""});
        Verify(open.SequenceEqual(Frame(3,1,6,4,79,112,101,110,0)));Console.WriteLine("PASS open network");
    }
}
