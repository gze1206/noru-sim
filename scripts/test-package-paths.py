# GH-11 AC-1
import pathlib, subprocess, tempfile, unittest, zipfile, zlib
CHECK = pathlib.Path(__file__).with_name('check-package-paths.ps1')
class PackagePaths(unittest.TestCase):
    def test_rejects_path_variants(self):
        fixtures = {
            'embedded.dll': b'MPDB' + (16).to_bytes(4, 'little') + zlib.compress(b'/home/user/file'),
            'odd.dll': b'X' + r'C:\Users\alice'.encode('utf-16le'),
            'escaped.json': b'{"path":"C:\\\\Users\\\\alice"}',
            'url.xml': b'<path>C:%5CUsers%5Calice</path>',
            'unix.xml': b'<path>%2Fhome%2Fperson%2Ffile</path>',
            'metadata.xml': b'<path>/Users/person/file</path>',
        }
        with tempfile.TemporaryDirectory() as directory:
            for name, contents in fixtures.items():
                with self.subTest(name=name):
                    package = pathlib.Path(directory) / (name + '.nupkg')
                    with zipfile.ZipFile(package, 'w') as archive:
                        archive.writestr(name, contents)
                    result = subprocess.run(['pwsh', '-NoProfile', '-File', str(CHECK), '-Package', str(package)], capture_output=True)
                    self.assertNotEqual(result.returncode, 0, name)
if __name__ == '__main__': unittest.main()
