using System;
using System.Linq;
using System.Collections.Generic;
using Fogvale;
class Survey {
    static void Check(bool valid,string reason){if(!valid)throw new Exception(reason);}
    static string Inspect(long seed,string type,int size){
        var elapsed=System.Diagnostics.Stopwatch.StartNew();
        var gen=new MapGenerator(seed,type,size,640){OpposingBases=true,Factions=2};
        var w=gen.Generate();
        var a=new Army(w);a.DeployRules();
        var s=a.Scene;
        elapsed.Stop();
        int Cell(int x,int z)=>(z-w.MinXZ)*size+x-w.MinXZ;
        int Num(UtilityKind kind)=>s.Services.Count(u=>u.Kind==kind);
        var connected=new HashSet<(int,int)>();
        var streets=new Queue<(int,int)>();
        foreach(var h in s.Villages){
            streets.Enqueue((h.I,h.J));connected.Add((h.I,h.J));
        }
        while(streets.Count>0){
            var (x,z)=streets.Dequeue();
            void Visit(int i,int j){
                if(!w.Inside(i,j)||s.Roads[Cell(i,j)]<=20||a.Map.Protected(i,j)||
                    w.WaterTop(i,j)!=Column.Dry||Math.Abs(w.Top(x,z)-w.Top(i,j))>1||!connected.Add((i,j)))return;
                streets.Enqueue((i,j));
            }
            Visit(x-1,z);Visit(x+1,z);Visit(x,z-1);Visit(x,z+1);
        }
        int doors=0;
        foreach(var b in s.Objects.Where(o=>o.Model.StartsWith("valley_")||o.Model=="hall"||o.Model=="library"||o.Model=="forge"||o.Model=="hq")){
            if(b.Model=="valley_fountain"||b.Model=="valley_battery")continue;
            var bounds=a.Map.Barriers.Single(q=>q.X==b.X&&q.Z==b.Z);
            int side=b.Model=="valley_pump"?-1:1;
            int x=b.X+side*(b.Turns==1?1:b.Turns==3?-1:0)*((int)bounds.HalfX+1);
            int z=b.Z+side*(b.Turns==0?1:b.Turns==2?-1:0)*((int)bounds.HalfZ+1);
            Check(connected.Contains((x,z)),$"No street at {seed} {type} {b.Model} {x},{z}");
            doors++;
        }
        int fieldArea=0;
        foreach(var plot in s.Plots){
            int lo=int.MaxValue,hi=int.MinValue;
            Check(plot.WaterDistance<=58&&s.Roads[Cell(plot.Gate.I,plot.Gate.J)]>=194,"Field access");
            Check(connected.Contains((plot.Gate.I,plot.Gate.J)),"Farm disconnected from town");
            Check(Math.Max(Math.Abs(plot.X-plot.Gate.I)-plot.HalfX,Math.Abs(plot.Z-plot.Gate.J)-plot.HalfZ)==1,"Gate disconnected");
            for(int x=plot.X-plot.HalfX;x<=plot.X+plot.HalfX;x++)
            for(int z=plot.Z-plot.HalfZ;z<=plot.Z+plot.HalfZ;z++){
                int k=Cell(x,z);fieldArea++;
                Check(w.WaterTop(x,z)==Column.Dry&&s.Crops[k]>0&&s.Roads[k]<=20&&!a.Map.Protected(x,z)&&!w.HasEdits(x,z),"Lot collision");
                int y=(int)w.Top(x,z);lo=Math.Min(lo,y);hi=Math.Max(hi,y);
            }
            Check(hi==lo&&plot.Gate.Y==lo,$"Stepped field {seed}/{type} at {plot.X},{plot.Z}, range={lo}..{hi}, gate={plot.Gate.Y}");
        }
        Check(fieldArea==s.Crops.Count(c=>c!=0),"Overlapping crops");
        foreach(var line in s.Services.GroupBy(u=>u.District)){
            var spans=line.Where(u=>u.Kind==UtilityKind.Cable).ToList();
            foreach(var u in line){
                var p=u.At;
                Check(w.WaterTop(p.I,p.J)==Column.Dry,"Submerged utility");
                if(u.Kind==UtilityKind.Lamp)Check(s.Roads[Cell(u.End.I,u.End.J)]>100&&p.Distance(u.End)<=5,"Detached lamp");
                if(u.Kind==UtilityKind.Intake)Check(w.WaterTop(u.End.I,u.End.J)!=Column.Dry,"Dry pipe");
                if(u.Kind==UtilityKind.Weir)Check(w.WaterTop((p.I+u.End.I)/2,(p.J+u.End.J)/2)!=Column.Dry,"Dam outside river");
                if(u.Kind==UtilityKind.Substation||u.Kind==UtilityKind.Pylon||u.Kind==UtilityKind.Feeder)
                    Check(spans.Count(c=>c.At.Equals(p)||c.End.Equals(p))==(u.Kind==UtilityKind.Pylon?2:1),"Dangling power line");
            }
        }
        Check(Num(UtilityKind.Cable)==Num(UtilityKind.Substation)*3&&Num(UtilityKind.Pylon)==Num(UtilityKind.Substation)*2,"Incomplete grid");
        int roots=0;
        foreach(var tree in s.Objects.Where(o=>o.Tree!=null)){
            roots++;
            for(int z=tree.Z-1;z<=tree.Z+1;z++)
            for(int x=tree.X-1;x<=tree.X+1;x++)
                Check(w.Inside(x,z)&&w.WaterTop(x,z)==Column.Dry,$"Wet tree {seed} {type} {tree.X},{tree.Z}");
        }
        Check(roots==s.TreeCount,"Missing tree instances");
        var lots=s.Objects.Where(o=>o.Model.StartsWith("valley_")).ToArray();
        foreach(var o in lots){
            var b=a.Map.Barriers.Single(q=>q.X==o.X&&q.Z==o.Z);
            Check(s.Villages.Any(c=>c.Distance(new Place(o.X,o.Y,o.Z))<=47),"Outside district");
            for(int j=o.Z-(int)b.HalfZ;j<=o.Z+b.HalfZ;j++)
            for(int i=o.X-(int)b.HalfX;i<=o.X+b.HalfX;i++){
                Check(w.WaterTop(i,j)==Column.Dry&&o.Y>=w.Top(i,j)&&o.Y-w.Top(i,j)<=1,"Unseated "+o.Model);
                Check(w.Top(i,j)>=b.Bottom&&!w.HasEdits(i,j),"Edited lot");
            }
            if(o.Model=="valley_pump"){
                int x=o.Turns==1?1:o.Turns==3?-1:0,z=o.Turns==0?1:o.Turns==2?-1:0;
                Check(Enumerable.Range(4,10).Any(d=>w.Inside(o.X+d*x,o.Z+d*z)&&w.WaterTop(o.X+d*x,o.Z+d*z)!=Column.Dry),"Dry intake");
            }
        }
        foreach(var road in w.Camps.Routes){
            Place At(int k)=>new Place(road[k].x,w.Top(road[k].x,road[k].z),road[k].z);
            for(int i=1;i<road.Length;i++)Check(a.Map.Sweep(At(i-1),At(i),Roster.tank),"Blocked road");
        }
        foreach(var m in s.ExternalMines)Check(a.Map.Sweep(m.approach,new Place(m.mine.I,w.Top(m.mine.I,m.mine.J),m.mine.J),Roster.worker),"Blocked mine "+m.mine);
        int Count(string id)=>lots.Count(o=>o.Model=="valley_"+id);
        int homes=Count("tenement")+Count("breach")+Count("cottage")+Count("barn")+Count("mill")+Count("arcade");
        int original=s.Objects.Count(o=>o.Model=="hall"||o.Model=="library"||o.Model=="forge"||o.Model=="hq");
        int bridges=s.Spans.Count(p=>p.kind==ProjectKind.Bridge),tunnels=s.Spans.Count(p=>p.kind==ProjectKind.Tunnel);
        Console.WriteLine($"{seed},{type},{size},{s.Villages.Count},{original},{homes},{Count("pump")},{Count("tower")},{Count("battery")},{Count("fountain")},{s.TreeCount},{s.Plots.Count},{fieldArea},{Num(UtilityKind.Substation)},{Num(UtilityKind.Pylon)},{Num(UtilityKind.Lamp)},{Num(UtilityKind.Intake)},{Num(UtilityKind.Weir)},{bridges},{tunnels},{elapsed.ElapsedMilliseconds},{doors}");
        return string.Join("|",s.Objects.Select(o=>$"{o.Model},{o.X},{o.Y},{o.Z},{o.Turns}"))+
            string.Join("|",s.Services.Select(u=>$"{u.Kind},{u.At},{u.End}"))+Convert.ToBase64String(s.Crops)+Convert.ToBase64String(s.Roads);
    }
    static void Main(){
        Console.WriteLine("seed,land,size,centres,oldLots,extraHomes,pump,tower,battery,fountain,trees,fields,area,substations,pylons,lamps,intakes,weirs,bridges,tunnels,genAndDeployMs,connectedEntrances");
        var one=Inspect(38,"plains",512);Check(one==Inspect(38,"plains",512),"Different objects on replay");
        foreach(var land in new[]{"lake","mixed","mountains","canyon","plains"})
            foreach(int seed in new[]{7,101})Inspect(seed,land,512);
        Inspect(3521958119,"canyon",512);Inspect(101,"mixed",1024);
        Inspect(10,"canyon",512);Inspect(3521958119,"canyon",1024);Inspect(3932389379,"plains",1024);
    }
}
