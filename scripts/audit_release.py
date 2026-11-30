"""Inspect release trees, nested ZIPs, and .NET manifest resources without executing them."""
import argparse
import getpass
import io
import json
import os
import re
import struct
import zipfile
from pathlib import Path

PRIVATE_SUFFIXES = {'.es3', '.sav', '.pdb', '.log', '.pem', '.key', '.pfx'}
PRIVATE_NAMES = {'settings.json', 'live.json', 'heartbeat.json', 'game-data-cache.json', 'save-hashes-before.json', 'database.json'}
CREDENTIALS = re.compile(rb'(?:ghp_[A-Za-z0-9]{25,}|github_pat_[A-Za-z0-9_]{30,}|sk-proj-[A-Za-z0-9_-]{20,}|AKIA[A-Z0-9]{16}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----)')

def resources(data):
    """Read the CLI resource directory. Each managed resource starts with its byte length."""
    if data[:2] != b'MZ':
        return []
    pe = struct.unpack_from('<I', data, 0x3c)[0]
    if data[pe:pe+4] != b'PE\0\0':
        return []
    sections_count = struct.unpack_from('<H', data, pe+6)[0]
    optional_size = struct.unpack_from('<H', data, pe+20)[0]
    optional = pe+24
    magic = struct.unpack_from('<H', data, optional)[0]
    directories = optional + (112 if magic == 0x20b else 96)
    cli_rva, cli_size = struct.unpack_from('<II', data, directories+14*8)
    sections = []
    for n in range(sections_count):
        section = optional+optional_size+n*40
        virtual_size, virtual_address, raw_size, raw_offset = struct.unpack_from('<IIII', data, section+8)
        sections.append((virtual_address, max(virtual_size, raw_size), raw_offset))
    def offset(rva):
        for base, size, start in sections:
            if base <= rva < base+size:
                return start+rva-base
        raise ValueError('Unmapped PE RVA')
    if not cli_rva or not cli_size:
        return []
    cli = offset(cli_rva)
    resource_rva, resource_size = struct.unpack_from('<II', data, cli+24)
    if not resource_rva:
        return []
    start = offset(resource_rva)
    end = start+resource_size
    result = []
    while start+4 <= end:
        length = struct.unpack_from('<I', data, start)[0]
        if not length:
            start += 4
            continue
        if start+4+length > end:
            raise ValueError('Invalid managed resource size')
        result.append(data[start+4:start+4+length])
        start = (start+4+length+7) & ~7
    return result

def audit(root, marker_file=None):
    markers = set()
    home = str(Path.home())
    if len(home) > 4:
        markers.add(home)
    username = getpass.getuser()
    if username and len(username) > 3:
        markers.add(username)
    if marker_file:
        markers.update(line.strip() for line in Path(marker_file).read_text(encoding='utf-8-sig').splitlines() if line.strip())
    encoded = [(value.encode(encoding).lower()) for value in markers for encoding in ('utf-8', 'utf-16-le')]
    issues = []
    counts = {'files': 0, 'archives': 0, 'managed_resources': 0}
    def scan(name, data, depth=0):
        if depth > 8:
            issues.append({'file': name, 'reason': 'container-depth-limit'})
            return
        counts['files'] += 1
        base = Path(name).name.lower()
        # The intact upstream source archive includes editor file associations.
        # It is not this app's runtime settings; markers/secrets are still scanned.
        upstream_editor_config = 'third-party-source/UnityDoorstop-4.6.0-source.zip!' in name and name.endswith('/.vscode/settings.json')
        if Path(base).suffix in PRIVATE_SUFFIXES or (base in PRIVATE_NAMES and not upstream_editor_config) or base.startswith('.env'):
            issues.append({'file': name, 'reason': 'private-file-type'})
        lower = data.lower()
        if any(value in lower for value in encoded):
            issues.append({'file': name, 'reason': 'private-marker'})
        if CREDENTIALS.search(data):
            issues.append({'file': name, 'reason': 'credential-pattern'})
        if data.startswith(b'PK\x03\x04'):
            counts['archives'] += 1
            with zipfile.ZipFile(io.BytesIO(data)) as archive:
                for entry in archive.infolist():
                    if not entry.is_dir():
                        scan(name+'!'+entry.filename, archive.read(entry), depth+1)
        if data.startswith(b'MZ'):
            try:
                embedded = resources(data)
            except (ValueError, struct.error, IndexError):
                issues.append({'file': name, 'reason': 'unreadable-managed-resource-directory'})
                return
            for index, blob in enumerate(embedded):
                counts['managed_resources'] += 1
                scan(name+'!resource-'+str(index), blob, depth+1)
    for file in sorted(Path(root).rglob('*')):
        if file.is_file():
            scan(file.relative_to(root).as_posix(), file.read_bytes())
    return {'passed': not issues, 'scope': 'publication files and nested resources', 'counts': counts, 'issues': issues}

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--root', required=True)
    parser.add_argument('--marker-file')
    parser.add_argument('--report', required=True)
    args = parser.parse_args()
    result = audit(args.root, args.marker_file)
    Path(args.report).parent.mkdir(parents=True, exist_ok=True)
    Path(args.report).write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps({'passed': result['passed'], 'counts': result['counts'], 'issue_count': len(result['issues'])}))
    raise SystemExit(0 if result['passed'] else 1)
