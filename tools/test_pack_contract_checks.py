"""Red/green controls for the shared change-set gate; no product checkouts are edited."""
import json
import unittest

from test_pack_contract import check_csharp, check_document, check_manifest


class ContractChecks(unittest.TestCase):
    def test_package_identity_comes_from_manifest_values(self):
        for repo, directory, name in [('Utils', 'Core', 'com.riseon.core'), ('Utils', 'Pause', 'com.riseon.core.pause'),
                                      ('Bootstrapper', '', 'com.riseon.bootstrap'), ('Debug', '', 'com.riseon.debug'),
                                      ('Achievement', 'Cloud', 'com.riseon.achievement.cloud')]:
            tag = name + '/1.2.3' if directory else 'v1.2.3'
            prefix = f'https://github.com/riseongamestudio/{repo}/blob/'
            suffix = '/' + (directory + '/' if directory else '') + 'README.md'
            package = {'name': name, 'version': '1.2.3', 'documentationUrl': prefix + tag + suffix}
            check_manifest(json.dumps(package).encode(), repo, directory)
            for wrong in [prefix + tag.replace('1.2.3', '1.2.2') + suffix, prefix + tag + '0' + suffix,
                          prefix + tag + suffix + '?version=1.2.3', prefix + tag + suffix.replace('README', 'OTHER'),
                          prefix.replace('github.com', 'example.com') + tag + suffix]:
                with self.subTest(repo=repo, wrong=wrong), self.assertRaises(ValueError):
                    check_manifest(json.dumps(dict(package, documentationUrl=wrong)).encode(), repo, directory)

    def test_byte_contract_rejects_all_newline_encodings(self):
        valid = b'\xef\xbb\xbfclass C {\r\n}'
        check_csharp(valid)
        for invalid in [valid[3:], valid + b'\r\n', valid + b'\n', valid.replace(b'\r\n', b'\n'),
                        valid.replace(b'\r\n', b'\r'), b'\xef\xbb\xbf//\xff']:
            with self.subTest(invalid=invalid), self.assertRaises((ValueError, UnicodeError)):
                check_csharp(invalid)

    def test_language_check_uses_markdown_prose_and_change_scope(self):
        inherited = '# History\n\n- \u0110\u0103ng k\u00fd c\u0169.\n'.encode('utf-8')
        check_document(inherited, inherited + b'\n- Register consumer callbacks.\n')
        for text in ['- \u0110\u0103ng k\u00fd m\u1edbi.', '> \u0110\u0103ng k\u00fd.', '## \u0110\u0103ng k\u00fd']:
            with self.subTest(text=text), self.assertRaises(ValueError):
                check_document(inherited, inherited + ('\n' + text).encode('utf-8'))
        check_document(b'', '```cs\n// \u0110\u0103ng k\u00fd\n```\nUse `\u0110\u0103ng k\u00fd` as input.'.encode('utf-8'))


if __name__ == '__main__':
    unittest.main()
