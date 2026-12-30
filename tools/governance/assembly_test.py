"""Architecture guard tests use isolated minimal projects, never modify game assets."""
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import unittest

from assemblies import discover, FOGVALE
from package import check_assemblies, DATA


class Layers(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.source = self.root / FOGVALE
        self.policy = self.root/"tools/governance/layers.json"
        self.policy.parent.mkdir(parents=True)
        self.rules = {
            "required":["Contracts","World","Client","Editor"],
            "allows":{"Contracts":[], "Rules":["Contracts"], "World":["Contracts","Rules"],
                      "Presentation":["Rules","World"], "Client":["World","Presentation"], "Editor":["Client"]}}
        self.policy.write_text(json.dumps(self.rules))
        self.cfg = {}
        self.define("Contracts","World/Core",1)
        self.define("Rules","World/Rules",2,["GUID:"+f"{1:032x}"])
        self.define("World","World",3,["Fogvale.Contracts","Fogvale.Rules"])
        self.define("Presentation","View/Render",4,["Fogvale.World"])
        self.define("Client","View",5,["Fogvale.World","Fogvale.Presentation"])
        self.define("Editor","Editor",6,["Fogvale.Client"])
        probe = self.source/"Testing"
        probe.mkdir()
        self.alias = probe/"Client.asmref"
        self.alias.write_text(json.dumps({"reference":"GUID:"+f"{5:032x}"}))
        (probe/"Sample.cs").touch()

    def define(self, name, folder, number, refs=None):
        dest = self.source/folder
        dest.mkdir(parents=True,exist_ok=True)
        file = self.cfg[name] = dest/(name+".asmdef")
        file.write_text(json.dumps(dict(name="Fogvale."+name, references=refs or [],
            noEngineReferences=folder.startswith("World"), autoReferenced=False,
            includePlatforms=["Editor"] if folder=="Editor" else [])))
        Path(str(file)+".meta").write_text(f"guid: {number:032x}\n")
        (dest/("FogvaleGame.cs" if name=="Client" else name+".cs")).touch()

    def test_ownership_and_topological_order(self):
        plan = discover(self.root)
        by_name = {unit["name"]:unit for unit in plan}
        self.assertEqual(by_name["Fogvale.Rules"]["references"],["Fogvale.Contracts"])
        self.assertEqual(by_name["Fogvale.World"]["files"],["World/World.cs"])
        self.assertIn("Testing/Sample.cs",by_name["Fogvale.Client"]["files"])
        for index, unit in enumerate(plan):
            self.assertTrue(set(unit["references"]) <= {u["name"] for u in plan[:index]})

    def swap(self, name, **changes):
        file = self.cfg[name]
        file.write_text(json.dumps({**json.loads(file.read_text()), **changes}))

    def test_reverse_edge(self):
        self.swap("Contracts",references=["Fogvale.World"])
        with self.assertRaisesRegex(ValueError,"Forbidden edge"):
            discover(self.root)

    def test_cycle_even_when_allowed(self):
        self.rules["allows"]["Rules"].append("World")
        self.policy.write_text(json.dumps(self.rules))
        self.swap("Rules",references=["Fogvale.World"])
        with self.assertRaisesRegex(ValueError,"Assembly cycle"):
            discover(self.root)

    def test_no_client_or_engine_in_simulation(self):
        self.rules["allows"]["Rules"].append("Client")
        self.policy.write_text(json.dumps(self.rules))
        self.swap("Rules",references=["Fogvale.Client"])
        with self.assertRaisesRegex(ValueError,"Client reference"):
            discover(self.root)
        self.swap("Rules",references=["Unity.Burst"])
        with self.assertRaisesRegex(ValueError,"unknown dependency"):
            discover(self.root)
        self.swap("Rules",noEngineReferences=False)
        with self.assertRaisesRegex(ValueError,"engine-free"):
            discover(self.root)

    def test_invalid_alias(self):
        self.alias.write_text(json.dumps({"reference":"Fogvale.World"}))
        with self.assertRaisesRegex(ValueError,"Incompatible source"):
            discover(self.root)
        self.alias.write_text(json.dumps({"reference":"GUID:"+"f"*32}))
        with self.assertRaisesRegex(ValueError,"Unknown project"):
            discover(self.root)

    def test_runtime_manifest_and_managed_files_both_required(self):
        plan = discover(self.root)
        runtime = [u["name"]+".dll" for u in plan if u["role"]!="editor"]
        managed = [DATA+"Managed/"+dll for dll in runtime]
        check_assemblies(plan,runtime,managed)
        for listing,files in [(runtime[1:],managed),(runtime,managed[1:]),
                              (runtime+["Fogvale.Editor.dll"],managed),
                              (runtime,managed+[DATA+"Managed/Fogvale.Editor.dll"])]:
            with self.assertRaisesRegex(ValueError,"layers differ"):
                check_assemblies(plan,listing,files)


if __name__=="__main__":
    unittest.main(verbosity=2)
