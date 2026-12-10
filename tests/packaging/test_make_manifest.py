import hashlib, importlib.util, pathlib, tempfile, unittest

spec = importlib.util.spec_from_file_location("mm", pathlib.Path(__file__).parents[2] / "packaging" / "make_manifest.py")
mm = importlib.util.module_from_spec(spec); spec.loader.exec_module(mm)


class ManifestTest(unittest.TestCase):
    def setUp(self):
        d = tempfile.mkdtemp()
        self.zip = pathlib.Path(d) / "p.zip"; self.zip.write_bytes(b"abc")

    def test_entry_has_md5_abi_url(self):
        m = mm.build(self.zip, "0.2.0.0", "https://x/p.zip", changelog="c")
        v = m[0]["versions"][0]
        self.assertEqual(v["checksum"], hashlib.md5(b"abc").hexdigest().upper())
        self.assertEqual((v["version"], v["sourceUrl"], v["changelog"]), ("0.2.0.0", "https://x/p.zip", "c"))
        self.assertRegex(v["targetAbi"], r"^\d+\.\d+\.\d+\.\d+$")

    def test_previous_versions_kept_newest_first_and_no_duplicates(self):
        first = mm.build(self.zip, "0.9.0.0", "u1")
        second = mm.build(self.zip, "0.10.0.0", "u2", previous=first)
        again = mm.build(self.zip, "0.10.0.0", "u3", previous=second)
        self.assertEqual([v["version"] for v in again[0]["versions"]], ["0.10.0.0", "0.9.0.0"])
        self.assertEqual(again[0]["versions"][0]["sourceUrl"], "u3")


if __name__ == "__main__":
    unittest.main()
