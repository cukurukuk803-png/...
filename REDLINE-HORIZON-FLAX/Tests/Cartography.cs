using System;
using System.IO;
using System.IO.Compression;
using System.Buffers.Binary;
using System.Text;
using Redline;

internal static class Cartography
{
    public static void Draw(Map map)
    {
        const int n=1024;
        var land=new Land(map);
        float step=land.Half*2f/n;
        byte[] raw=new byte[n*(1+3*n)];
        for(int j=0;j<n;j++)
        for(int i=0;i<n;i++)
        {
            float x=(i+.5f)*step-land.Half,z=(j+.5f)*step-land.Half;
            float h=land.Height(x,z),lit=(land.Height(x+step,z+step)-h)/step;
            float shade=Math.Clamp(.84f+lit*.65f,.38f,1.45f);
            if(h%20<step*.13f) shade*=.76f;
            var (r,g,b)=land.Surface(x,z) switch
            {
                Ground.Asphalt=>(169,181,193), Ground.Gravel=>(109,102,86), Ground.Rock=>(77,79,88),
                Ground.Dirt or Ground.Mud=>(96,79,63),_=>(44,80,71)
            };
            if(map==Map.Horizon && h<1) { (r,g,b)=(22,52,76);shade=1; }
            int k=j*(1+3*n)+1+i*3;
            raw[k]=(byte)(r*shade);raw[k+1]=(byte)(g*shade);raw[k+2]=(byte)(b*shade);
        }
        Directory.CreateDirectory("Raw/Maps");
        using var file=File.Create($"Raw/Maps/{map}.png");
        file.Write(new byte[]{137,80,78,71,13,10,26,10});
        void Put(uint v)
        {
            Span<byte> bytes=stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(bytes,v);
            file.Write(bytes);
        }
        void Chunk(string key,byte[] data)
        {
            Put((uint)data.Length);
            uint crc=uint.MaxValue;
            foreach(var block in new[]{Encoding.ASCII.GetBytes(key),data})
            {
                file.Write(block);
                foreach(byte v in block)
                {
                    crc^=v;
                    for(int bit=0;bit<8;bit++) crc=(crc>>1)^((crc&1)==1?0xedb88320u:0);
                }
            }
            Put(~crc);
        }
        Chunk("IHDR",new byte[]{0,0,4,0,0,0,4,0,8,2,0,0,0});
        using var png=new MemoryStream();
        using(var zlib=new ZLibStream(png,CompressionLevel.Optimal,true)) zlib.Write(raw);
        Chunk("IDAT",png.ToArray());Chunk("IEND",Array.Empty<byte>());
    }
}
