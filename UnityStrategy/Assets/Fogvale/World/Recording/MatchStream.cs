using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Threading;

namespace Fogvale
{
    // The simulation owns exactly one mutable buffer. The worker only sees sealed
    // buffers. Each disk block is independently compressed and can survive a torn tail.
    internal sealed class MatchStream : IDisposable
    {
        readonly BlockingCollection<MemoryStream> pending=new BlockingCollection<MemoryStream>(16);
        readonly ConcurrentQueue<MemoryStream> spare=new ConcurrentQueue<MemoryStream>();
        readonly Thread consumer;
        readonly string name;
        volatile string error;
        long bytesWritten,uncompressedBytes;
        volatile int blocks;
        public long BytesWritten=>Interlocked.Read(ref bytesWritten);
        public long UncompressedBytes=>Interlocked.Read(ref uncompressedBytes);
        public int Blocks=>blocks;
        public int QueueWaits {get;private set;}
        public string Error=>error;
        public BinaryWriter Current {get;private set;}
        MemoryStream block;
        bool closed;
        public MatchStream(string path){
            name=path;Next();
            consumer=new Thread(Write){IsBackground=true,Name="Fogvale match recorder"};
            consumer.Start();
        }
        void Next(){
            if(!spare.TryDequeue(out block))block=new MemoryStream(65536);
            block.SetLength(0);
            Current=new BinaryWriter(block,System.Text.Encoding.UTF8,true);
        }
        public void Flush(bool force=false){
            if(error!=null||closed||block.Length==0||!force&&block.Length<524288)return;
            // Never silently discard a tick. Apply backpressure only when severely behind.
            while(error==null&&!pending.TryAdd(block,20))QueueWaits++;
            if(error==null)Next();
        }
        static readonly uint[] crcTable=Table();
        static uint[] Table(){
            var t=new uint[256];
            for(uint i=0;i<t.Length;i++){
                uint c=i;
                for(int k=0;k<8;k++)c=(c&1)==0?c>>1:(c>>1)^0xedb88320u;
                t[i]=c;
            }
            return t;
        }
        static uint Crc(byte[] data,int length){
            uint c=0xffffffff;
            for(int i=0;i<length;i++)c=crcTable[(c^data[i])&255]^(c>>8);
            return ~c;
        }
        void Write(){
            try{
                using(var f=new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.Read,65536))
                using(var w=new BinaryWriter(f))
                using(var packed=new MemoryStream()){
                    w.Write(new byte[]{70,86,82,50}); // FVR2 carries variable-length faction data.
                    int serial=0;
                    foreach(var raw in pending.GetConsumingEnumerable()){
                        packed.SetLength(0);
                        int length=(int)raw.Length;
                        using(var z=new DeflateStream(packed,CompressionLevel.Fastest,true))
                            z.Write(raw.GetBuffer(),0,length);
                        int size=(int)packed.Length;
                        w.Write(serial++);w.Write(length);w.Write(size);w.Write(Crc(raw.GetBuffer(),length));
                        w.Write(packed.GetBuffer(),0,size);w.Flush();
                        Interlocked.Add(ref uncompressedBytes,length);
                        Interlocked.Exchange(ref bytesWritten,f.Position);blocks=serial;
                        if(raw.Capacity<=2097152)spare.Enqueue(raw);
                    }
                    f.Flush(true);
                }
            }catch(Exception x){error=x.Message;}
        }
        public void Dispose(){
            if(closed)return;
            Flush(true);closed=true;
            pending.CompleteAdding();consumer.Join();
            Current.Dispose();pending.Dispose();
        }
    }
}
