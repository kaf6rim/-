"""Exercise the real Git index in disposable repositories, independent of the game tree."""
from pathlib import Path
import json
import subprocess
from tempfile import TemporaryDirectory
import unittest

from scope import ASSETS, POLICY, ROOT, check, permitted


WORLD = ASSETS+"Fogvale/World/"
HERE = WORLD+"Terrain/"
OTHER = WORLD+"Combat/"


def meta(guid):
    return f"fileFormatVersion: 2\nguid: {guid:032x}\n"


class Scope(unittest.TestCase):
    def git(self,*args):
        return subprocess.check_output(["git","-c","user.name=Test","-c","user.email=test@example.invalid",
                                        "-c","commit.gpgsign=false","-c","core.autocrlf=false",*args],cwd=self.root)

    def put(self,name,data):
        path = self.root/name
        path.parent.mkdir(parents=True,exist_ok=True)
        path.write_text(data,encoding="utf8",newline="\n")

    def setUp(self):
        folder = TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.git("init","-q","-b","local/parallel-integration")
        self.put(POLICY,(ROOT/POLICY).read_text(encoding="utf8"))
        self.put("README.md","base")
        for i,p in enumerate([ASSETS+"Fogvale",WORLD[:-1],HERE[:-1],OTHER[:-1]],1):
            self.put(p+".meta",meta(i))
        for i,p in enumerate([HERE+"Plain.cs",OTHER+"Shell.cs"],5):
            self.put(p,"// "+p)
            self.put(p+".meta",meta(i))
        self.commit()
        self.git("switch","-q","-c","local/terrain-agent")

    def commit(self):
        self.git("add","-A")
        self.git("commit","-qm","test")

    def test_clean_committed_staged_and_untracked(self):
        self.put(HERE+"Plain.cs","committed")
        self.commit()
        self.put(HERE+"山 脊.cs","new")
        self.put(HERE+"山 脊.cs.meta",meta(20))
        self.git("add",HERE+"山 脊.cs")
        with self.assertRaisesRegex(ValueError,"Missing .meta"):
            check(self.root)
        self.git("add",HERE+"山 脊.cs.meta")
        self.put(HERE+"谷地.cs","untracked")
        self.put(HERE+"谷地.cs.meta",meta(21))
        self.put(HERE+"山 脊.cs","unstaged")
        domain,_,paths = check(self.root)
        self.assertEqual(domain,"terrain")
        self.assertEqual(len(paths),5)
        self.assertEqual(len(check(self.root,base="HEAD")[2]),4)

    def test_stage_cannot_be_hidden_by_working_copy(self):
        self.put("README.md","changed")
        self.git("add","README.md")
        self.put("README.md","base")
        with self.assertRaisesRegex(ValueError,"README"):
            check(self.root)

    def test_committed_foreign_edit(self):
        self.put(OTHER+"Shell.cs","changed")
        self.commit()
        with self.assertRaisesRegex(ValueError,"Shell.cs"):
            check(self.root)

    def test_scopes_protected_and_branch_selection(self):
        policy = json.loads((self.root/POLICY).read_text(encoding="utf8"))
        for p in ("World.asmdef","x.asmref.meta","Shared.prefab","Battle.unity","A.asset","Rules.json",
                  "Contracts/Api.cs","PublicContracts.cs","GameSettings.cs","Config/Data.cs"):
            self.assertFalse(permitted(policy,"terrain",HERE+p),p)
        self.assertFalse(permitted(policy,"ui",ASSETS+"Fogvale/Testing/Unexpected.cs"))
        self.assertTrue(permitted(policy,"ui",ASSETS+"Fogvale/Testing/FieldCheck.cs.meta"))
        self.assertFalse(permitted(policy,"tools","tools/governance/layers.json"))
        self.assertFalse(permitted(policy,"terrain",HERE[:-1]+"Else/Test.cs"))
        with self.assertRaisesRegex(ValueError,"Domain differs"):
            check(self.root,"combat")
        self.git("switch","-q","local/parallel-integration")
        with self.assertRaisesRegex(ValueError,"specify --domain"):
            check(self.root)
        self.assertFalse(check(self.root,"terrain","HEAD")[2])

    def test_working_copy_cannot_change_policy(self):
        self.put(POLICY,"{}")
        self.put(OTHER+"New.cs","untracked")
        with self.assertRaisesRegex(ValueError,"New.cs.*owners.json"):
            check(self.root)

    def test_both_sides_of_rename(self):
        self.git("mv",OTHER+"Shell.cs",HERE+"Moved.cs")
        self.git("mv",HERE+"Plain.cs",OTHER+"Stolen.cs")
        with self.assertRaisesRegex(ValueError,"Shell.cs.*Stolen.cs"):
            check(self.root)

    def test_metadata_on_rename_and_delete(self):
        for ext in ("",".meta"):
            self.git("mv",HERE+"Plain.cs"+ext,HERE+"Moved.cs"+ext)
        self.assertEqual(len(check(self.root)[2]),4)
        self.put(HERE+"Moved.cs.meta",meta(22))
        with self.assertRaisesRegex(ValueError,"Changed Unity GUID"):
            check(self.root)
        self.put(HERE+"Moved.cs.meta",meta(5))
        self.commit()
        (self.root/(HERE+"Moved.cs")).unlink()
        with self.assertRaisesRegex(ValueError,"Orphan"):
            check(self.root)
        (self.root/(HERE+"Moved.cs.meta")).unlink()
        self.assertEqual(len(check(self.root)[2]),4)
        (self.root/(OTHER+"Shell.cs")).unlink()
        with self.assertRaisesRegex(ValueError,"Shell.cs"):
            check(self.root)

    def test_duplicate_and_directory_metadata(self):
        self.put(HERE+"Sub/Other.cs","new")
        self.put(HERE+"Sub/Other.cs.meta",meta(22))
        with self.assertRaisesRegex(ValueError,"Missing directory"):
            check(self.root)
        self.put(HERE+"Sub.meta",meta(23))
        self.assertEqual(len(check(self.root)[2]),3)
        self.put(HERE+"Sub/Other.cs.meta",meta(6))
        with self.assertRaisesRegex(ValueError,"Duplicate Unity GUID"):
            check(self.root)

    def test_untracked_move_must_preserve_guid(self):
        (self.root/(HERE+"Plain.cs")).rename(self.root/(HERE+"Other.cs"))
        (self.root/(HERE+"Plain.cs.meta")).unlink()
        self.put(HERE+"Other.cs.meta",meta(23))
        with self.assertRaisesRegex(ValueError,"Lost Unity GUID"):
            check(self.root)


if __name__=="__main__":
    unittest.main(verbosity=2)
