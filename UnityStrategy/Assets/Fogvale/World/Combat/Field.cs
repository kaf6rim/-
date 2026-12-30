using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public interface ICombatLog {
        void Emit(string kind,int side,params object[] fields);
        long Shot {get;set;}
    }
    // Synchronous effects. Path edits, construction cancellation and defeat
    // belong to their owners. A weapon never opens the economic ledger.
    public interface ICombatField {
        ICombatLog Log {get;}
        IWorkInterrupt Interrupt {get;}
        IReadOnlyList<Unit> Units {get;}
        IReadOnlyList<Post> Posts {get;}
        IReadOnlyList<Post> Sites(int side);
        int Sides {get;}
        bool Visible(int side,int x,int z);
        bool Protected(int x,int z);
        bool MoveInternal(Unit unit,Place goal);
        bool StopInternal(Unit unit);
        void Destroyed(Post post);
        void Destroyed(Unit unit);
        void Impact(Place at,Block material);
        void Explosion(Place at,float radius);
        void AirHit(int side);
#if BALANCE
        void Shot();
        void ImpactMetrics(Contact t,int damage);
#endif
    }
}
