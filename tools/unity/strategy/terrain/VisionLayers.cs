using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Collections.Generic;
using Fogvale;

// Contact-only observations of the tunnel and the underside of a bridge.
// This fixture runs after the independent terrain-level Vision.cs comparison.
static class VisionLayers {
    static Unit UnitAt(int id,int side,double x,double y,double z,string key="rifle"){
        var t=TrialRules.Find(key);
        return new Unit(id,t.Spec,new Place(x,y,z),0){Side=side,Type=t,Hp=t.Health};
    }
    static VoxelWorld World(){
        var cols=new Column[256*256];
        for(int x=-128;x<128;x++)for(int z=-128;z<128;z++){
            int y=Math.Abs(x)<=3&&Math.Abs(z)<=12?7:0;
            cols[(z+128)*256+x+128]=new Column(y,Block.Grass);
        }
        return new VoxelWorld(256,320,cols);
    }
    static void Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(Directory.Exists(args[0]))throw new IOException("fresh output needed");
        Directory.CreateDirectory(args[0]);
        var w=World();var info=new[]{new Recon(w),new Recon(w),new Recon(w)};
        var view=new VisionOrders(info);
        var posts=Array.Empty<Post>();
        Unit a=UnitAt(1,0,-10,0,0),b=UnitAt(2,1,10,0,0);
        var actors=new List<Unit>{a,b};
        void Scan()=>view.Observe(actors,posts,_=>posts);
        using var sw=new StreamWriter(Path.Combine(args[0],"layers.csv"));
        sw.WriteLine("case,cell_state,contact,expected,third,Mx");
        void Check(string name,bool expected,bool? expectGrid=null){
            Scan();
            bool contact=info[0].ContactVisible(b),third=info[2].ContactVisible(b);
            int lit=info[0].At(b.Position.I,b.Position.J);
            sw.WriteLine($"{name},{lit},{contact},{expected},{third},{info[0].Lit.Count}");
            if(contact!=expected||third||expectGrid.HasValue&&expectGrid.Value!=(lit==2))
                throw new InvalidOperationException(name);
        }
        Check("ridge",false,false);
        for(int x=-3;x<=3;x++)for(int z=-2;z<=2;z++)for(int y=0;y<4;y++)w.Dig(x,y,z);
        Check("open",true,false);
        w.Set(0,1,0,Block.Cobble);
        Check("choked",false,false);
        w.Dig(0,1,0);
        Check("restored",true,false);
        b.Position=new Place(1,0,0);
        Check("targetInside",true);
        a.Position=new Place(-2,0,0);
        Check("bothInside",true,false);
        b.Position=new Place(10,0,0);
        Check("observerInside",true,false);
        b.Position=new Place(-2,7,0);
        Check("roof",false,false);
        a.Position=new Place(-2,7,0);b.Position=new Place(-2,0,0);
        Check("underRoof",false,true);
        a=actors[0]=UnitAt(4,0,-2,19,0,"spotter");
        Check("airAboveCave",false,true);
        b=actors[1]=UnitAt(5,1,-2,7,0);
        Check("roofFromAir",true,true);
        a=actors[0]=UnitAt(6,0,-2,0,0);
        b=actors[1]=UnitAt(7,1,-2,19,0,"fighter");
        Check("aircraftAboveCave",false,false);
        a.Position=new Place(-10,0,0);b.Position=new Place(10,25,0);
        // A known boundary of column-based fog. A high aircraft over an
        // unobserved open-air column does not reveal that column by itself.
        Check("airOverHiddenGround",false,false);
        b=actors[1]=UnitAt(2,1,10,0,0);
        a.Position=new Place(-10,0,0);b.Position=new Place(20,0,0);
        Check("beyond",false,false);
        a.Position=new Place(-10,0,0);b.Position=new Place(10,0,6);
        Check("sideWall",false,false);
        a.Position=new Place(-10,0,0);b.Position=new Place(10,0,1);
        Check("diagonal",true,false);
        b.Position=new Place(10,0,5);
        Check("movingTarget",false,false);
        b.Position=new Place(10,0,0);
        Check("returningTarget",true,false);
        a.Position=new Place(40,0,0);b.Position=new Place(40,0,0);
        var slab=new Piece(Block.Wood,false,ProjectKind.Bridge,Grade.Normal,120,Shape.Slab,true,5,5,.25,Part.Deck);
        w.Set(40,5,0,slab);
        a.Position=new Place(40,5,0);
        Check("bridge",false,true);
        a.Position=new Place(36,0,0);
        Check("sideUnderBridge",true);
        a.Position=new Place(40,5,0);
        Check("verticalSlab",false,true);
        actors.Add(UnitAt(3,0,39,0,0));
        Check("allyBelow",true,true);
        actors.RemoveAt(2);
        Check("allyGone",false,true);
        w.Dig(40,5,0);
        Check("destroyed",true,true);
        var ramp=new Piece(Block.Wood,false,ProjectKind.Ramp,Grade.Normal,120,Shape.Ramp,true,4.5,5.5,.25,Part.Deck);
        w.Set(40,4,0,ramp);
        Check("ramp",false,true);
        a.Position=new Place(39,0,0);
        Check("underRamp",true);
        w.Dig(40,4,0);
        Check("plain",true,true);
        b.Position=new Place(80,0,0);
        Check("outOfRange",false,false);
        using var bench=new StreamWriter(Path.Combine(args[0],"layerPerf.csv"));
        bench.WriteLine("perSide,pattern,n,p50_ms,p95_ms,lookups1000_ms,contacts");
        foreach(int n in new[]{24,192})foreach(bool moving in new[]{false,true}){
            actors.Clear();
            for(int i=0;i<n;i++)for(int side=0;side<2;side++)
                actors.Add(UnitAt(i*2+side+1,side,side==0?-10:10,0,i%21-10));
            double[] samples=new double[40];int contacts=0;
            for(int t=-12;t<samples.Length;t++){
                if(moving)for(int j=1;j<actors.Count;j+=2){
                    var u=actors[j];
                    u.Position=new Place(10+(t&1)*.12,0,u.Position.Z);
                }
                var clock=Stopwatch.StartNew();Scan();clock.Stop();
                if(t>=0)samples[t]=clock.Elapsed.TotalMilliseconds;
            }
            Array.Sort(samples);
            var timer=Stopwatch.StartNew();
            for(int j=0;j<100;j++)for(int i=1;i<actors.Count;i+=2)
                if(info[0].ContactVisible(actors[i]))contacts++;
            timer.Stop();
            bench.WriteLine($"{n},{(moving?"moving":"still")},{samples.Length},{samples[19]:F4},{samples[37]:F4},{timer.Elapsed.TotalMilliseconds*10/n:F4},{contacts/100}");
        }
        Console.WriteLine("layer checks passed");
    }
}
