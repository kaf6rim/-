using System;
using System.Linq;
using Fogvale;
class Survey {
    static void Check(bool valid,string reason){if(!valid)throw new Exception(reason);}
    static string Inspect(long seed,string type,int size){
        var gen=new MapGenerator(seed,type,size,640){OpposingBases=true,Factions=2};
        var w=gen.Generate();
        var a=new Army(w);a.DeployRules();
        var s=a.Scene;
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
        Console.WriteLine($"{seed},{type},{size},{s.Villages.Count},{original},{homes},{Count("pump")},{Count("tower")},{Count("battery")},{Count("fountain")},{s.TreeCount}");
        return string.Join("|",s.Objects.Select(o=>$"{o.Model},{o.X},{o.Y},{o.Z},{o.Turns}"));
    }
    static void Main(){
        Console.WriteLine("seed,land,size,centres,oldLots,extraHomes,pump,tower,battery,fountain,trees");
        var one=Inspect(38,"plains",512);Check(one==Inspect(38,"plains",512),"Different objects on replay");
        foreach(var land in new[]{"lake","mixed","mountains","canyon","plains"})
            foreach(int seed in new[]{7,101})Inspect(seed,land,512);
        Inspect(3521958119,"canyon",512);Inspect(101,"mixed",1024);
    }
}
