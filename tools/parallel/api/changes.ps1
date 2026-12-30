# Used by verify.ps1 -Test. Never touch the integration lock or the game's sources.
Invoke-ApiLock $source "$dest/project.lock" '--write'
Invoke-ApiLock $source "$dest/project.lock" '--check'
$fixture="$dest/fixture"
$sample="$dest/sample.lock"
foreach ($name in 'Core','Mid','App','Other','Extra') {
    New-Item -ItemType Directory -Path "$fixture/$name" | Out-Null
}
'{"name":"Core"}' | Set-Content "$fixture/Core/Own.asmdef"
'guid: 123456789012345678901234567890ab' | Set-Content "$fixture/Core/Own.asmdef.meta"
'{"reference":"GUID:123456789012345678901234567890ab"}' | Set-Content "$fixture/Extra/Shared.asmref"
'{"name":"Mid","references":["GUID:123456789012345678901234567890ab"]}' | Set-Content "$fixture/Mid/Mid.asmdef"
'{"name":"App","references":["Mid"]}' | Set-Content "$fixture/App/App.asmdef"
'{"name":"Other"}' | Set-Content "$fixture/Other/Other.asmdef"
$part="$fixture/Extra/Api.cs"
$code=@"
using System;
namespace Demo {
    public enum E : short { A=7, B }
    public interface I { int Read(); }
    public class Base {}
    public class API : Base, I {
        public int Read() => 1;
        public int Cost(int count=2) => count;
        public event Action Ping;
        public int Stock {get;private set;}
        public int Amount;
        public const int Max=3;
        internal int Hidden;
#if BALANCE
        public int Counter;
#else
        public int Regular;
#endif
    }
}
"@
$code | Set-Content $part
Invoke-ApiLock $fixture $sample '--write'
$code.Replace('=> 1;', '=> 2; /* comment */').Replace('Hidden','PrivateState') | Set-Content $part
Invoke-ApiLock $fixture $sample '--check'
$cases=[ordered]@{
    Type=@('class API','class Renamed')
    Method=@('int Cost(','int Price(')
    Default=@('count=2','count=3')
    Property=@('private set','set')
    Field=@('int Amount','long Amount')
    Constant=@('Max=3','Max=4')
    Enum=@('A=7','A=8')
    Event=@('event Action','event Func<int>')
    Base=@(': Base, I',': I')
    Interface=@(': Base, I',': Base')
    Balance=@('int Counter','int OtherCounter')
    DefaultBuild=@('int Regular','int OtherRegular')
}
foreach ($item in $cases.GetEnumerator()) {
    $code.Replace($item.Value[0],$item.Value[1]) | Set-Content $part
    $lines=Invoke-ApiLock $fixture $sample '--check' 1
    if ($lines -notcontains 'API changed: Core' -or $lines -notcontains 'Downstream: App, Mid') {
        throw "Wrong API impact for $($item.Key)"
    }
    "PASS rejected $($item.Key) change"
}
$code | Set-Content $part
Invoke-ApiLock $fixture $sample '--check'
"PASS API self-test $dest"
