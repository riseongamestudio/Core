"""Check the linked-pack change set from immutable Git objects, not working trees."""
import argparse
from collections import Counter
import json
from pathlib import Path
import re
import subprocess
from urllib.parse import urlparse

from markdown_it import MarkdownIt

PACKS = {'core': ('Core', ('Core', 'Pause')), 'bootstrap': ('Bootstrap', ('',)),
         'debug': ('Debug', ('',)), 'achievement': ('Achievement', ('Cloud',))}
VIETNAMESE = re.compile('[\u0102\u0103\u0110\u0111\u01a0\u01a1\u01af\u01b0\u1ea0-\u1ef9]')


def git(root, *args):
    return subprocess.run(['git', '-C', str(root), *args], check=True, capture_output=True, timeout=30).stdout


def blob(root, ref, path):
    return git(root, 'show', f'{ref}:{path}')


def check_manifest(data, repository, directory):
    package = json.loads(data.decode('utf-8-sig'))
    version = package['version']
    tag = package['name'] + '/' + version if directory else 'v' + version
    expected = '/riseongamestudio/' + repository + '/blob/' + tag + '/' + (directory + '/' if directory else '') + 'README.md'
    url = urlparse(package['documentationUrl'])
    if (url.scheme, url.netloc, url.path, url.params, url.query, url.fragment) != ('https', 'github.com', expected, '', '', ''):
        raise ValueError(f'documentationUrl must match package version {version}: {expected}')


def check_csharp(data):
    if not data.startswith(b'\xef\xbb\xbf'):
        raise ValueError('C# requires UTF-8 BOM')
    data[3:].decode('utf-8', errors='strict')
    if b'\n' in data.replace(b'\r\n', b'') or b'\r' in data.replace(b'\r\n', b''):
        raise ValueError('C# requires CRLF, without bare CR or LF')
    if data.endswith((b'\n', b'\r')):
        raise ValueError('C# must not have a final newline')


def prose(data):
    tokens = MarkdownIt().parse(data.decode('utf-8-sig'))
    return Counter(child.content for token in tokens if token.type == 'inline'
                   for child in token.children or [] if child.type == 'text')


def check_document(old, new):
    # Inspect newly introduced prose; historical entries and fenced/inline code are outside this change set.
    for text in (prose(new) - prose(old)):
        if VIETNAMESE.search(text):
            raise ValueError('new pack prose must be English: ' + text[:100])


def check_repository(root, base, ref, directories):
    errors = []
    base = git(root, 'rev-parse', '--verify', base + '^{commit}').decode().strip()
    ref = git(root, 'rev-parse', '--verify', ref + '^{commit}').decode().strip()
    for directory in directories:
        path = (directory + '/' if directory else '') + 'package.json'
        try:
            check_manifest(blob(root, ref, path), root.name, directory)
        except (ValueError, KeyError, TypeError) as error:
            errors.append(path + ': ' + str(error))
    paths = git(root, 'diff', '--name-only', '-z', '--diff-filter=ACMR', base, ref).decode().split('\0')
    for path in filter(None, paths):
        try:
            if path.endswith('.cs'):
                check_csharp(blob(root, ref, path))
            elif path.endswith('.md'):
                previous = subprocess.run(['git', '-C', str(root), 'show', f'{base}:{path}'], capture_output=True, timeout=30)
                check_document(previous.stdout if previous.returncode == 0 else b'', blob(root, ref, path))
        except (ValueError, UnicodeError) as error:
            errors.append(path + ': ' + str(error))
    return {'root': str(root), 'base': base, 'sha': ref, 'errors': errors}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--projects-root', type=Path, required=True)
    parser.add_argument('--receipt', type=Path, required=True)
    for name in PACKS:
        parser.add_argument('--' + name + '-base', required=True)
        parser.add_argument('--' + name + '-ref', required=True)
    args = parser.parse_args()
    results = [check_repository(args.projects_root / repo, getattr(args, name + '_base'), getattr(args, name + '_ref'), directories)
               for name, (repo, directories) in PACKS.items()]
    args.receipt.parent.mkdir(parents=True, exist_ok=True)
    args.receipt.write_text(json.dumps(results, indent=2), encoding='utf-8')
    errors = [result['root'] + '/' + error for result in results for error in result['errors']]
    print('\n'.join(errors) if errors else 'PASS: pinned package versions, changed English prose, and C# byte contracts')
    return 1 if errors else 0


if __name__ == '__main__':
    raise SystemExit(main())
