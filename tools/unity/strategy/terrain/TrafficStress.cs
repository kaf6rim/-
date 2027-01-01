using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Diagnostics;
using Fogvale;

// Headless planner cost only. Same map and endpoints for each script version.
// A sealed map exercises the exhausted budget even when there is no solution.
static class TrafficStress {
    static Passage Fixture(string scenario){
        const int size=512;
        var cells=new Column[size*size];
        for(int i=0;i<cells.Length;i++){
            int x=i%size-size/2,z=i/size-size/2;
            bool wall=Math.Abs(x)<=3&&(scenario=="sealed"||scenario=="detour"&&Math.Abs(z)<=24);
            cells[i]=new Column(wall?6:0,Block.Grass);
        }
        var camps=new CampPlan(new CampPlan.Site(73,72,true,1,1,0,0,0),
            new CampPlan.Site(-73,72,true,1,1,0,0,0),new (int,int)[0],0,0);
        return new Passage(new VoxelWorld(size,180,cells,38,camps));
    }
    static void Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(Directory.Exists(args[0]))throw new IOException("Select unused output");
        Directory.CreateDirectory(args[0]);
        using var w=File.CreateText(Path.Combine(args[0],"stress.csv"));
        w.WriteLine("scenario,count,iteration,ms,bytes,iterations16,expanded,legs,length");
        foreach(string scenario in new[]{"straight","detour","sealed"}){
            var map=Fixture(scenario);
            int count=scenario=="straight"?256:scenario=="detour"?32:1;
            var start=new Place(-30,0,0);
            var end=new Place(30,0,0);
            for(int iteration=0;iteration<=5;iteration++){
                int ticks=0;
                Route final=null;
                var sw=Stopwatch.StartNew();
                long begin=GC.GetAllocatedBytesForCurrentThread();
                for(int trial=0;trial<count;trial++){
                    final=new Route(map,Roster.worker,start,end);
                    do{ticks++;}while(!final.Advance(16));
                }
                long bytes=GC.GetAllocatedBytesForCurrentThread()-begin;
                sw.Stop();
                var at=start;
                double length=0;
                foreach(var leg in final.Path){
                    if(!map.Sweep(at,leg.End,Roster.worker))throw new Exception("Invalid walk");
                    length+=at.Distance(leg.End);at=leg.End;
                }
                if((scenario=="sealed")!=(final.Path.Count==0))throw new Exception("Unexpected reachability");
                w.WriteLine($"{scenario},{count},{iteration},{sw.Elapsed.TotalMilliseconds:F4},{bytes},{ticks/count},{final.Expanded},{final.Path.Count},{length:F2}");
                w.Flush();
            }
        }
    }
}
