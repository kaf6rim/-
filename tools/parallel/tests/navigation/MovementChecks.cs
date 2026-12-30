using System;
using System.Linq;
using Fogvale;

// Runs outside the game assemblies. No scene, privileged Unit construction or engine.
public static class MovementChecks
{
    static readonly UnitSpec Foot = TrialRules.Find("rifle").Spec;
    static readonly UnitSpec Heavy = TrialRules.Find("tank").Spec;

    static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    static Passage Map(Func<int,int,Column> sample, int size = 32)
    {
        var columns = new Column[size * size];
        for (int i = 0; i < columns.Length; ++i)
            columns[i] = sample(i % size - size/2, i / size - size/2);
        return new Passage(new VoxelWorld(size, 32, columns));
    }

    static Route Plan(Passage map, UnitSpec spec, Place start, Place goal)
    {
        long revision = map.World.Revision;
        var route = new Route(map, spec, start, goal);
        for (int i = 0; i < 10000 && !route.Complete; ++i)
        {
            int before = route.Expanded;
            route.Advance(16);
            Check(route.Expanded - before <= 16, "Planning exceeded the expansion budget");
        }
        Check(route.Complete && route.Revision == revision, "Planning did not finish on its input revision");
        Check(map.World.Revision == revision, "Route planning modified the world");
        var point = start;
        foreach (var leg in route.Path)
        {
            Check(map.Recheck(point, leg.End, spec, leg.Cuts), $"Illegal leg {point} -> {leg.End}");
            point = leg.End;
        }
        Check(route.Path.Count == 0 || point.Equals(goal), "Path stops short of the order");
        return route;
    }

    static void Bridge()
    {
        // A trench crossing the entire map has exactly two narrow, level bridges.
        var map = Map((x,z) => new Column(Math.Abs(x) <= 1 ? -4 : 0, Block.Stone));
        var world = map.World;
        var deck = new Piece(Block.Stone, kind: ProjectKind.Bridge, shape: Shape.Slab,
                             low: 0, high: 0, thickness: .25, role: Part.Deck);
        foreach (int z in new[] { 0, 5 })
            for (int x = -1; x <= 1; ++x)
                Check(world.Set(x,-1,z,deck), "Could not place a bridge deck");
        var start = new Place(-6,0,0);
        var goal = new Place(6,0,0);
        var first = Plan(map, Foot, start, goal);
        Check(first.Path.Count == 1 && map.Link(start,goal,Foot), "Direct bridge unavailable");
        Check(world.Dig(0,-1,0), "Could not remove the middle deck");
        Check(map.Changed(start,goal,first.Revision) && !map.Link(start,goal,Foot) &&
              !map.Recheck(start,goal,Foot,first.Path[0].Cuts), "Broken link survived in a cache");
        var detour = Plan(map, Foot, start, goal);
        Check(detour.Path.Any(leg => leg.End.Z >= 4.5), "Replan failed to take the second bridge");
        Check(world.Dig(0,-1,5), "Could not break the bypass");
        Check(Plan(map,Foot,start,goal).Path.Count == 0, "Route crossed a severed trench");
        Check(world.Set(0,-1,0,deck) && map.Link(start,goal,Foot), "Cached rejection survived repair");
        Check(Plan(map,Foot,start,goal).Path.Count == 1, "Repaired bridge not selected");
        Console.WriteLine($"PASS bridge direct -> {detour.Path.Count} bypass legs -> blocked -> repaired");
    }

    static void Crush()
    {
        var map = Map((x,z) => new Column(x < 0 ? 0 : 2, Block.Grass));
        var a = new Place(-3,0,0);
        var b = new Place(3,2,0);
        Check(!map.Sweep(a,b,Heavy) && map.Crossing(a,b,Foot) == null, "Illegal unassisted climb");
        var route = Plan(map,Heavy,a,b);
        var cuts = route.Path.Single(leg => leg.Cuts != null).Cuts;
        var lip = new GridPoint(0,1,0);
        Check(cuts.Contains(lip) && map.World.Top(0,0) == 2, "No intact planned lip");
        map.CommitContact(a,Heavy,cuts);
        Check(map.World.Revision == route.Revision, "Distant vehicle cut terrain");
        map.CommitContact(new Place(-2,0,0),Heavy,cuts);
        int changed = cuts.Count(c => map.World.Top(c.X,c.Z) == c.Y);
        Check(map.World.Top(0,0) == 1 && changed > 0 && changed < cuts.Count,
              "First contact must cut only overlapping cells");
        long revision = map.World.Revision;
        map.CommitContact(new Place(-2,0,0),Heavy,cuts);
        Check(map.World.Revision == revision, "Repeated contact cut the lip twice");
        Console.WriteLine($"PASS planning left all {cuts.Count} cells intact, first contact cut {changed}");
    }

    static void Clearance()
    {
        var map = Map((x,z) => new Column(0, Block.Stone), 96);
        var movement = new Movement(map,Array.Empty<Unit>(),() => 0,u => false,(_,__) => {},(_,__) => {});
        var a = new Place(-5,0,0);
        var b = new Place(5,0,0);
        var obstacle = new Barrier(0,0,2,2,0,8);
        var direct = Plan(map,Foot,a,b);
        Check(direct.Path.Count == 1 && map.Link(a,b,Foot), "Open link blocked");
        Check(map.World.Set(42,0,42,Block.Stone) && !map.Changed(a,b,direct.Revision),
              "Remote edit invalidated unrelated chunks");
        map.Add(obstacle);
        Check(movement.AirFloor(0,0) == 8 && !map.Link(a,b,Foot), "Footprint missing from movement queries");
        Check(Plan(map,Foot,a,b).Path.Count > 1, "No ground detour around footprint");
        map.Unregister(obstacle);
        Check(movement.AirFloor(0,0) == 0 && map.Link(a,b,Foot), "Footprint survived removal");
        Console.WriteLine("PASS local invalidation, ground detour and flight clearance");
    }

    static void Water()
    {
        // A level water surface above broad steps stays stable during initial settling.
        var map = Map((x,z) => new Column(-Math.Clamp((x+2)/4,0,3),Block.Stone,water: 0));
        var dry = new Place(0,0,0);
        var shallow = new Place(4,-1,0);
        var deep = new Place(8,-2,0);
        Check(map.Factor(dry,Heavy) == 1, "Unexpected dry speed");
        map.Roads = Enumerable.Repeat((byte)1, map.World.Size * map.World.Size).ToArray();
        Check(map.Factor(dry,Heavy) == 1, "Road applied a speed bonus");
        Check(map.Stand(shallow,Foot) && !map.Stand(deep,Foot) &&
              map.Stand(deep,Heavy) && !map.Stand(new Place(12,-3,0),Heavy), "Wrong water limits");
        Check(map.Factor(shallow,Foot) == Foot.Wade && Foot.Wade < 1 &&
              map.Factor(deep,Heavy) == Heavy.Wade && Heavy.Wade < 1, "Road hid the wading penalty");
        Console.WriteLine("PASS roads cosmetic, wading penalties and different depth limits");
    }

    public static void Main()
    {
        Bridge();
        Crush();
        Clearance();
        Water();
    }
}
