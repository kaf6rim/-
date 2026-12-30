"""FVR2 schema tests in memory. No Unity player, fixture files or original data required."""
from io import BytesIO
from pathlib import Path
import struct
from tempfile import TemporaryDirectory
import unittest
import zlib

from fvr2 import Match, FrameLog


def pack(fmt, *values):
    return struct.pack("<"+fmt, *values)


def string(text):
    raw = text.encode()
    if len(raw) >= 128:
        raise ValueError("use short strings in fixtures")
    return bytes([len(raw)])+raw


def block(i, body):
    writer = zlib.compressobj(level=1, wbits=-15)
    raw = writer.compress(body)+writer.flush()
    return pack("4I", i, len(body), len(raw), zlib.crc32(body))+raw


def row(tag, rid, fields):
    return tag.encode()+pack("ii", rid, len(fields))+fields


def event(name, side, **fields):
    body = b"E"+string(name)+pack("ii", side, len(fields))
    for k,v in fields.items():
        body += string(k)
        if isinstance(v, int):
            body += b"i"+pack("i", v)
        elif isinstance(v, str):
            body += b"s"+string(v)
        else:
            body += b"p"+pack("3d", *v)
    return body


def fixture(*, n=3, result=3, rollback=False, invalid_source=False):
    """Two ticks. The last faction has two deposits in a single step."""
    h = b"H"+b"".join(map(string, ("T0", "Game", "Engine", "Strategy")))
    h += pack("q", 7)+string("plains")+pack("7i2d", 4, 512, -2, -64, 512, 7, 1, 0, .05)
    h += string("schema-test")+pack("ii", 100, n)+b"".join(string(str(i)) for i in range(n))
    h += pack("i6d", 2, 0, 1, 0, 1, 1, 0)
    for z in range(-2, 2):
        h += b"M"+pack("i",z)+pack("hh5B", 1,-32768,0,0,0,0,0)*4
    balances = [100]*n
    raw = b"FVR2"+block(0,h)
    positions = [(i % 4 - 2, 1, i//4-2) for i in range(n)] + [(0,1,0),(1,1,0)]
    owners = list(range(n))+[n-1,n-1]
    for tick in (0, 1):
        body = b"["+pack("id",tick,tick*.05)
        down = set()
        if tick:
            body += event("ore",n-1,delta=2,balance=101 if rollback else 102,reason="mine",post=1 if invalid_source else n+1)
            body += event("ore",n-1,delta=3,balance=105,reason="mine",post=n+2)
            balances[-1] = 105
            if result:
                down = {s for s in range(n) if s != result-1}
                for s in down:
                    body += event("eliminated", s, at=positions[s])
        body += b"="
        for s, ore in enumerate(balances):
            body += row("T",s,pack("idd4i3di?dd",ore,0,0,10,150,8,0,0,1,0,0,s in down,0,-1000))
            body += b"I"+pack("ii?i",s,tick,True,-1)
            body += row("K",s,pack("i",0))
        for rid,(side,at) in enumerate(zip(owners,positions),1):
            post = pack("7i??",side,0 if rid<=n else 3,1,0 if side in down else 100,100,1,0,False,True)
            post += pack("6di",*at,.5,1,.5,0)+pack("6d",*at,*at)+pack("5d",0,0,0,0,0)
            post += pack("ii2d",0,0,0,.75 if rid>n else 0)
            body += row("P",rid,post)+row("N",rid,pack("i",0))
        body += row("R",0,pack("i",0))
        body += b"]"+pack("5i",tick, tick*result,0,n+2,0)+pack(f"{n}iqqii",*balances,0,0,0,0)
        raw += block(1+tick,body)
    return raw+block(3,b"Z"+pack("id",1,.05)+string("T1")+pack("i",result)+string("test")+pack(f"{n}i",*balances))


def restore(raw, recover=False):
    m = Match()
    for _ in m.frames(BytesIO(raw), recover):
        pass
    return m


class Verify(unittest.TestCase):
    def test_many(self):
        for n in (2,3,4,6):
            m = restore(fixture(n=n,result=n))
            self.assertEqual(m.ledger,[100]*(n-1)+[105])
            self.assertEqual(m.end["result"], n)
            self.assertEqual(sum(m.mine_sources[n-1].values()),5)
            self.assertEqual(m.factions[n-1]["extraDepositsSameTick"],1)
            self.assertEqual(len(m.vision),n)
            self.assertEqual(m.posts[n+1]["remainder"],.75)
            self.assertTrue(m.summary()["factions"][n-1]["winner"])

    def test_draw_and_exit(self):
        self.assertEqual(restore(fixture(result=-1)).end["result"],-1)
        self.assertFalse(restore(fixture(result=0)).eliminated)

    def test_frame_log(self):
        with TemporaryDirectory() as d:
            path = Path(d)/"frames.csv"
            path.write_text("frame,sec,wallMs,logicMs,live,shots,workingMiB,cpuMs,managedMiB,result\n"
                            "0,0,17,0,0,0,150,11,70,0\n1,0,15,0,0,0,,,,0\n2,0.05,18,1,0,0,155,34,72,3\n")
            probes = FrameLog(path)
            match = Match()
            for frame in match.frames(BytesIO(fixture())):
                probes.compare(frame)
            report = probes.summary(match)
            self.assertEqual(report["fps"],60)
            self.assertEqual(report["distinctTicks"],2)
            self.assertEqual(report["peakWorkingMiB"],155)

    def test_cannot_validate_from_end_balance_alone(self):
        with self.assertRaisesRegex(ValueError, "transaction mismatch"):
            restore(fixture(rollback=True))
        with self.assertRaisesRegex(ValueError, "wrong mine source"):
            restore(fixture(invalid_source=True))

    def test_torn_and_corrupt(self):
        raw = fixture()
        broken = raw[:-len(block(3,b"Z"+pack("id",1,.05)+string("T1")+pack("i",3)+string("test")+pack("3i",100,100,105)))-1]
        with self.assertRaisesRegex(ValueError, "truncated"):
            restore(broken)
        self.assertEqual(restore(broken,True).tick,0)
        bad = bytearray(raw)
        bad[16] ^= 1
        with self.assertRaisesRegex(ValueError, "CRC"):
            restore(bad,True)


if __name__ == "__main__":
    unittest.main()
