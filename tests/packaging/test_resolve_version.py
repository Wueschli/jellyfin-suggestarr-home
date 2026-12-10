import importlib.util, pathlib, unittest

spec = importlib.util.spec_from_file_location("rv", pathlib.Path(__file__).parents[2] / "packaging" / "resolve_version.py")
rv = importlib.util.module_from_spec(spec); spec.loader.exec_module(rv)


def key(v):
    return tuple(int(p) for p in v.split("."))


class ResolveVersionTest(unittest.TestCase):
    def test_mapping(self):
        self.assertEqual(rv.resolve("v0.2.0"), ("0.2.0.100", False))
        self.assertEqual(rv.resolve("v0.2.0-alpha.1"), ("0.2.0.1", True))
        self.assertEqual(rv.resolve("v0.2.0-beta.1"), ("0.2.0.31", True))
        self.assertEqual(rv.resolve("v1.10.3-beta.69"), ("1.10.3.99", True))

    def test_order_within_a_release(self):
        order = ["v0.2.0-alpha.1", "v0.2.0-alpha.29", "v0.2.0-beta.1", "v0.2.0-beta.69", "v0.2.0"]
        versions = [rv.resolve(t)[0] for t in order]
        self.assertEqual(versions, sorted(versions, key=key))

    def test_next_release_and_legacy_sort_correctly(self):
        self.assertGreater(key(rv.resolve("v0.2.0-alpha.1")[0]), key("0.1.0.0"))
        self.assertGreater(key(rv.resolve("v0.2.1-alpha.1")[0]), key(rv.resolve("v0.2.0")[0]))

    def test_rejects_bad_tags(self):
        for bad in ["0.2.0", "v0.2", "v0.2.0-rc.1", "v0.2.0-beta.0", "v0.2.0-beta.70", "v0.2.0-alpha.30", "v0.2.0-beta", "v0.2.0.1"]:
            with self.assertRaises(ValueError, msg=bad):
                rv.resolve(bad)


if __name__ == "__main__":
    unittest.main()
