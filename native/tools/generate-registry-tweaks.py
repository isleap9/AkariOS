"""Builds native/data/registry_tweaks.json from the tweak definitions in src/Tweaks.

Only Toggles and Choices whose whole behaviour is their Registry rows (no script blocks) are
emitted. A Choice's single Registry row is its template: each choice value is written into it.
"""
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TWEAKS = os.path.join(ROOT, 'src', 'Tweaks')
OUT = os.path.join(ROOT, 'native', 'data', 'registry_tweaks.json')
ACTIONS_OUT = os.path.join(ROOT, 'native', 'data', 'actions.json')


class Parser:
    def __init__(self, text, variables):
        self.s = text
        self.i = 0
        self.vars = variables

    def eof(self):
        return self.i >= len(self.s)

    def skip(self):
        while self.i < len(self.s):
            c = self.s[self.i]
            if c in ' \t\r\n':
                self.i += 1
                continue
            if c == '#':
                while self.i < len(self.s) and self.s[self.i] not in '\r\n':
                    self.i += 1
                continue
            if self.s.startswith('<#', self.i):
                j = self.s.find('#>', self.i + 2)
                self.i = len(self.s) if j < 0 else j + 2
                continue
            break

    def parse_string(self, quote):
        self.i += 1
        out = []
        while self.i < len(self.s):
            c = self.s[self.i]
            if quote == "'" and c == "'":
                if self.i + 1 < len(self.s) and self.s[self.i + 1] == "'":
                    out.append("'")
                    self.i += 2
                    continue
                self.i += 1
                return ''.join(out)
            if quote == '"':
                if c == '`' and self.i + 1 < len(self.s):
                    out.append(self.s[self.i + 1])
                    self.i += 2
                    continue
                if c == '"':
                    if self.i + 1 < len(self.s) and self.s[self.i + 1] == '"':
                        out.append('"')
                        self.i += 2
                        continue
                    self.i += 1
                    val = ''.join(out)

                    def sub(m):
                        name = m.group(1)
                        if name.lower().startswith('env:'):
                            return os.environ.get(name[4:], '')
                        return str(self.vars.get(name, m.group(0)))

                    return re.sub(r'\$([A-Za-z_][A-Za-z0-9_:]*)', sub, val)
                out.append(c)
                self.i += 1
                continue
            if c == '`' and self.i + 1 < len(self.s):
                out.append(self.s[self.i + 1])
                self.i += 2
                continue
            out.append(c)
            self.i += 1
        return ''.join(out)

    def skip_block(self):
        depth = 0
        while self.i < len(self.s):
            c = self.s[self.i]
            if c in "'\"":
                self.parse_string(c)
                continue
            if c == '{':
                depth += 1
            elif c == '}':
                depth -= 1
                if depth == 0:
                    self.i += 1
                    break
            self.i += 1
        return {'__scriptblock': True}

    def parse_value(self):
        self.skip()
        if self.eof():
            return None
        if self.s.startswith('@{', self.i):
            return self.parse_hash()
        if self.s.startswith('@(', self.i):
            return self.parse_array()
        c = self.s[self.i]
        if c == '{':
            return self.skip_block()
        if c == "'":
            return self.parse_string("'")
        if c == '"':
            return self.parse_string('"')
        if c == '$':
            m = re.match(r'\$([A-Za-z_][A-Za-z0-9_:]*)', self.s[self.i:])
            if m:
                self.i += len(m.group(0))
                name = m.group(1)
                low = name.lower()
                if low == 'true':
                    return True
                if low == 'false':
                    return False
                if low == 'null':
                    return None
                return self.vars.get(name, None)
        m = re.match(r'-?0x[0-9a-fA-F]+|-?\d+', self.s[self.i:])
        if m:
            self.i += len(m.group(0))
            try:
                return int(m.group(0), 0)
            except Exception:
                return int(m.group(0))
        m = re.match(r'[A-Za-z_][A-Za-z0-9_\-]*', self.s[self.i:])
        if m:
            self.i += len(m.group(0))
            return m.group(0)
        self.i += 1
        return c

    def parse_key(self):
        self.skip()
        if self.eof():
            return ''
        c = self.s[self.i]
        if c in "'\"":
            return self.parse_string(c)
        m = re.match(r'\$[A-Za-z_][A-Za-z0-9_:]*', self.s[self.i:])
        if m:
            self.i += len(m.group(0))
            return str(self.vars.get(m.group(0)[1:], m.group(0)))
        m = re.match(r'[A-Za-z0-9_()\-]+', self.s[self.i:])
        if m:
            self.i += len(m.group(0))
            return m.group(0)
        self.i += 1
        return c

    def parse_hash(self):
        self.i += 2
        d = {}
        while True:
            self.skip()
            if self.eof():
                break
            if self.s[self.i] == '}':
                self.i += 1
                break
            if self.s[self.i] in ';,)':
                self.i += 1
                continue
            key = self.parse_key()
            self.skip()
            if self.i < len(self.s) and self.s[self.i] == '=':
                self.i += 1
                d[key] = self.parse_value()
            else:
                d[key] = True
        return d

    def parse_array(self):
        self.i += 2
        arr = []
        while True:
            self.skip()
            if self.eof():
                break
            if self.s[self.i] == ')':
                self.i += 1
                break
            if self.s[self.i] in ',;':
                self.i += 1
                continue
            arr.append(self.parse_value())
        return arr


def parse_file(path):
    with open(path, encoding='utf-8-sig', errors='ignore') as f:
        s = f.read()
    p = Parser(s, {})
    for _ in range(120):
        p.skip()
        if p.eof():
            return None
        if p.s.startswith('@{', p.i):
            return p.parse_hash()
        if p.s[p.i] == '$':
            m = re.match(r'\$([A-Za-z_][A-Za-z0-9_]*)\s*=', p.s[p.i:])
            if m:
                name = m.group(1)
                p.i += len(m.group(0))
                p.vars[name] = p.parse_value()
                continue
        nl = p.s.find('\n', p.i)
        if nl < 0:
            return None
        p.i = nl + 1
    return None


def has_script(value):
    if isinstance(value, dict):
        if value.get('__scriptblock'):
            return True
        return any(has_script(v) for v in value.values())
    if isinstance(value, list):
        return any(has_script(v) for v in value)
    return False


def norm(value):
    if isinstance(value, dict):
        return {k: norm(v) for k, v in value.items()}
    if isinstance(value, list):
        return [norm(v) for v in value]
    return value


def clean_row(raw):
    row = {}
    for key in ('Path', 'Name', 'Type', 'Value', 'Default', 'Entry', 'Mask'):
        if key in raw:
            k = key.lower() if key != 'Type' else 'type'
            v = raw[key]
            if key in ('Value', 'Default'):
                if has_script(v) or isinstance(v, list):
                    return None
            elif isinstance(v, (dict, list)):
                return None
            row[k] = v
    if 'path' not in row or not isinstance(row['path'], str):
        return None
    return row


SCRIPT_KEYS = ('Apply', 'Revert', 'Detect', 'Check', 'Before', 'After', 'Prepare', 'Actions')


def apply_block(raw):
    m = re.search(r'Apply\s*=\s*\{', raw)
    if not m:
        return ''
    i = m.end()
    depth = 1
    start = i
    n = len(raw)
    while i < n and depth > 0:
        c = raw[i]
        if c == "'":
            i += 1
            while i < n:
                if raw[i] == "'":
                    if i + 1 < n and raw[i + 1] == "'":
                        i += 2
                        continue
                    break
                i += 1
        elif c == '"':
            i += 1
            while i < n:
                if raw[i] == '`':
                    i += 2
                    continue
                if raw[i] == '"':
                    break
                i += 1
        elif c == '#':
            while i < n and raw[i] not in '\r\n':
                i += 1
            continue
        elif c == '{':
            depth += 1
        elif c == '}':
            depth -= 1
            if depth == 0:
                return raw[start:i]
        i += 1
    return raw[start:]


def strip_comments(text):
    lines = []
    for line in text.splitlines():
        line = line.strip()
        if not line or line.startswith('#'):
            continue
        lines.append(line)
    return ' '.join(lines)


def parse_quoted(text):
    text = text.strip()
    if not text.startswith("'"):
        return None
    i = 1
    out = []
    while i < len(text):
        if text[i] == "'":
            if i + 1 < len(text) and text[i + 1] == "'":
                out.append("'")
                i += 2
                continue
            return ''.join(out), text[i + 1:]
        out.append(text[i])
        i += 1
    return None


def parse_start_process(stmt):
    rest = stmt[len('Start-Process'):].strip()
    target = None
    args = []
    if rest.startswith('-FilePath'):
        rest = rest[len('-FilePath'):].strip()
    if rest.startswith("'"):
        parsed = parse_quoted(rest)
        if not parsed:
            return None
        target, rest = parsed
        rest = rest.strip()
    if target is None:
        return None
    if rest.startswith('-ArgumentList') or rest.startswith('-args'):
        kw = '-ArgumentList' if rest.startswith('-ArgumentList') else '-args'
        rest = rest[len(kw):].strip()
        while rest:
            parsed = parse_quoted(rest)
            if not parsed:
                return None
            value, rest = parsed
            args.append(value)
            rest = rest.strip()
            if rest.startswith(','):
                rest = rest[1:].strip()
            elif rest:
                return None
    elif rest:
        return None
    return {'target': target, 'args': args}


def parse_open_block(block):
    text = strip_comments(block)
    if not text:
        return None
    # Split on ';' only when at top level (no braces in these simple blocks)
    stmts = [x.strip() for x in re.split(r'\s*;\s*', text) if x.strip()]
    opens = []
    for stmt in stmts:
        if stmt.startswith('Start-Process '):
            parsed = parse_start_process(stmt)
            if not parsed:
                return None
            opens.append(parsed)
        else:
            return None
    return opens


def parse_winget_tool(block):
    m = re.search(r"Open-AkariWingetTool\s+'([^']+)'\s+'([^']+)'", block)
    if not m:
        return None
    target = re.search(r"Start-Process\s+'([^']+)'", block)
    return {'id': m.group(1), 'exe': m.group(2)}


def collect_actions():
    opens = {}
    winget = {}
    for dirpath, dirnames, filenames in os.walk(TWEAKS):
        rel = os.path.relpath(dirpath, TWEAKS)
        parts = rel.split(os.sep)
        if len(parts) != 2:
            continue
        for filename in sorted(filenames):
            if not filename.endswith('.ps1'):
                continue
            path = os.path.join(dirpath, filename)
            with open(path, encoding='utf-8-sig', errors='ignore') as f:
                raw = f.read()
            if not re.search(r"Kind\s*=\s*'Action'", raw):
                continue
            idm = re.search(r"Id\s*=\s*'([^']+)'", raw)
            if not idm:
                continue
            tid = idm.group(1)
            block = apply_block(raw)
            if not block:
                continue
            w = parse_winget_tool(block)
            if w is not None:
                winget[tid] = w
                continue
            o = parse_open_block(block)
            if o:
                opens[tid] = o
    return {'opens': opens, 'winget': winget}


def main():
    out = {}
    stats = {}
    for dirpath, dirnames, filenames in os.walk(TWEAKS):
        rel = os.path.relpath(dirpath, TWEAKS)
        parts = rel.split(os.sep)
        if len(parts) != 2:
            continue
        for filename in sorted(filenames):
            if not filename.endswith('.ps1'):
                continue
            path = os.path.join(dirpath, filename)
            try:
                h = parse_file(path)
            except Exception:
                stats['parse-error'] = stats.get('parse-error', 0) + 1
                continue
            if not isinstance(h, dict) or not isinstance(h.get('Id'), str):
                stats['no-id'] = stats.get('no-id', 0) + 1
                continue
            h = norm(h)
            tid = h['Id']
            kind = h.get('Kind', 'Toggle')
            if kind not in ('Toggle', 'Choice'):
                stats['kind'] = stats.get('kind', 0) + 1
                continue
            registry = h.get('Registry')
            if not registry and kind == 'Choice' and h.get('Category') == 'Power plan':
                with open(path, encoding='utf-8-sig', errors='ignore') as raw_file:
                    raw_text = raw_file.read()
                pm = re.search(r"Set-PowerSettingChoice\s+'([^']+)'\s+'([^']+)'", raw_text)
                if pm:
                    choices = []
                    for c in h.get('Choices') or []:
                        if not isinstance(c, dict):
                            continue
                        val = c.get('Value')
                        if isinstance(val, (dict, list)) or val is None:
                            continue
                        label = c.get('Label') or str(val)
                        choices.append({'value': val, 'label': str(label)})
                    if choices:
                        entry = {
                            'kind': 'PowerChoice',
                            'rows': [],
                            'subgroup': pm.group(1),
                            'setting': pm.group(2),
                            'choices': choices,
                        }
                        for key in ('Recommended', 'Default'):
                            if key in h and not isinstance(h[key], (dict, list)):
                                entry[key.lower()] = h[key]
                        if h.get('Reboot'):
                            entry['reboot'] = True
                        out[tid] = entry
                        stats['powerchoice'] = stats.get('powerchoice', 0) + 1
                        continue
            special_rows = None
            if tid == 'update-no-driver-updates':
                special_rows = [
                    {'path': 'HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Device Metadata', 'name': 'PreventDeviceMetadataFromNetwork', 'type': 'DWord', 'value': 1, 'default': 0},
                    {'path': 'HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\DriverSearching', 'name': 'SearchOrderConfig', 'type': 'DWord', 'value': 0, 'default': 1},
                    {'path': 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\Device Metadata', 'name': 'PreventDeviceMetadataFromNetwork', 'type': 'DWord', 'value': 1, 'default': None},
                    {'path': 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\DeviceInstall\\Settings', 'name': 'DisableSendGenericDriverNotFoundToWER', 'type': 'DWord', 'value': 1, 'default': None},
                    {'path': 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\DeviceInstall\\Settings', 'name': 'DisableSendRequestAdditionalSoftwareToWER', 'type': 'DWord', 'value': 1, 'default': None},
                    {'path': 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\DriverSearching', 'name': 'SearchOrderConfig', 'type': 'DWord', 'value': 0, 'default': None},
                    {'path': 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate', 'name': 'SetAllowOptionalContent', 'type': 'DWord', 'value': 0, 'default': None},
                    {'path': 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate', 'name': 'AllowTemporaryEnterpriseFeatureControl', 'type': 'DWord', 'value': 0, 'default': None},
                    {'path': 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate', 'name': 'ExcludeWUDriversInQualityUpdate', 'type': 'DWord', 'value': 1, 'default': None},
                    {'path': 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU', 'name': 'IncludeRecommendedUpdates', 'type': 'DWord', 'value': 0, 'default': None},
                    {'path': 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU', 'name': 'EnableFeaturedSoftware', 'type': 'DWord', 'value': 0, 'default': None},
                ]
            elif tid == 'update-store-auto-update':
                special_rows = [
                    {'path': 'HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\WindowsStore\\WindowsUpdate', 'name': 'AutoDownload', 'type': 'DWord', 'value': 2, 'default': None},
                    {'path': 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\WindowsStore', 'name': 'AutoDownload', 'type': 'DWord', 'value': 2, 'default': None},
                ]
            elif tid == 'update-defer-policy':
                excluded = '{e6cf1350-c01b-414d-a61f-263d3d4dd9f9};{e0789628-ce08-4437-be74-2495b842f43b};{b54e7d24-7add-49f4-88bb-9837d47477fb};{68c5b0a3-d1a6-4553-ae49-01d3a7827828};{b4832bd8-e735-4766-9727-7d0ffa644277};{28bc8804-5382-4bae-93aa-13c905f28542};{cd5ffd1e-e257-4a05-9d88-c83a7125d4c9};{0f1afbec-90ef-4651-9e37-030fedc944c8};{ebfc1fc5-71a4-4f7b-9aca-3b9a503104a0};{9920c092-3d99-4a1b-865a-673135c5a4fc}'
                wu = 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate'
                ux = 'HKLM:\\SOFTWARE\\Microsoft\\WindowsUpdate\\UX\\Settings'
                special_rows = [
                    {'path': wu, 'name': 'DeferFeatureUpdates', 'type': 'DWord', 'value': 1, 'default': None},
                    {'path': wu, 'name': 'DeferFeatureUpdatesPeriodInDays', 'type': 'DWord', 'value': 730, 'default': None},
                    {'path': wu, 'name': 'DeferQualityUpdates', 'type': 'DWord', 'value': 1, 'default': None},
                    {'path': wu, 'name': 'DeferQualityUpdatesPeriodInDays', 'type': 'DWord', 'value': 730, 'default': None},
                    {'path': wu, 'name': 'ExcludeUpdateClassifications', 'type': 'String', 'value': excluded, 'default': None},
                    {'path': ux, 'name': 'DeferFeatureUpdates', 'type': 'DWord', 'value': 1, 'default': None},
                    {'path': ux, 'name': 'DeferFeatureUpdatesPeriodInDays', 'type': 'DWord', 'value': 730, 'default': None},
                    {'path': ux, 'name': 'DeferQualityUpdates', 'type': 'DWord', 'value': 1, 'default': None},
                    {'path': ux, 'name': 'DeferQualityUpdatesPeriodInDays', 'type': 'DWord', 'value': 730, 'default': None},
                ]
            if special_rows is not None:
                entry = {'kind': 'Toggle', 'rows': special_rows}
                if h.get('Reboot'):
                    entry['reboot'] = True
                if h.get('Explorer'):
                    entry['explorer'] = True
                if h.get('Requires'):
                    req = h.get('Requires')
                    entry['requires'] = [req] if isinstance(req, str) else req
                out[tid] = entry
                stats['specialrows'] = stats.get('specialrows', 0) + 1
                continue
            if isinstance(registry, dict):
                rows = [registry]
            elif isinstance(registry, list):
                rows = registry
            else:
                stats['no-registry'] = stats.get('no-registry', 0) + 1
                continue
            if not rows:
                stats['no-registry'] += 1
                continue
            scripted_keys = [k for k in SCRIPT_KEYS if k in h and has_script(h.get(k))]
            if 'Value' in h and has_script(h['Value']):
                scripted_keys.append('Value')
            if scripted_keys and set(scripted_keys) != {'After'}:
                stats['scripted'] = stats.get('scripted', 0) + 1
                continue
            cleaned = []
            bad = False
            for raw in rows:
                if not isinstance(raw, dict):
                    bad = True
                    break
                row = clean_row(raw)
                if row is None or '$' in str(row.get('path', '')):
                    bad = True
                    break
                if kind == 'Toggle':
                    if 'value' in row and has_script(row['value']):
                        bad = True
                        break
                cleaned.append(row)
            if bad or not cleaned:
                stats['bad-row'] = stats.get('bad-row', 0) + 1
                continue
            entry = {'kind': kind, 'rows': cleaned}
            if h.get('Reboot'):
                entry['reboot'] = True
            if h.get('Explorer'):
                entry['explorer'] = True
            req = h.get('Requires')
            if isinstance(req, str):
                entry['requires'] = [req]
            elif isinstance(req, list):
                entry['requires'] = req
            for key in ('Confirm',):
                if isinstance(h.get(key), str):
                    entry[key.lower()] = h[key]
            if kind == 'Choice':
                choices = []
                for c in h.get('Choices') or []:
                    if not isinstance(c, dict):
                        continue
                    val = c.get('Value')
                    if isinstance(val, (dict, list)) or val is None:
                        continue
                    label = c.get('Label') or str(val)
                    choices.append({'value': val, 'label': str(label)})
                if not choices:
                    stats['choice-no-values'] = stats.get('choice-no-values', 0) + 1
                    continue
                entry['choices'] = choices
                for key in ('Recommended', 'Default'):
                    if key in h:
                        v = h[key]
                        if isinstance(v, list) or has_script(v):
                            bad = True
                            break
                        entry[key.lower()] = v
                if bad:
                    stats['choice-bad'] = stats.get('choice-bad', 0) + 1
                    continue
                if h.get('Editable'):
                    entry['editable'] = True
            else:
                if any('entry' in r or 'mask' in r for r in cleaned):
                    stats['parts'] = stats.get('parts', 0) + 1
            out[tid] = entry
            stats[kind.lower()] = stats.get(kind.lower(), 0) + 1

    # Native service switches and the FR33THY services-off Toggle, from the PSD1 data files.
    services_psd = os.path.join(TWEAKS, 'Advanced', 'Services', 'Files', 'services.psd1')
    switches_psd = os.path.join(TWEAKS, 'Advanced', 'Services', 'Files', 'switches.psd1')
    if os.path.exists(services_psd) and os.path.exists(switches_psd):
        services_data = parse_file(services_psd) or {}
        defaults = {}
        all_rows = []
        for row in services_data.get('Services') or []:
            if not isinstance(row, dict) or 'Name' not in row:
                continue
            defaults[row['Name']] = row.get('Default', 3)
            all_rows.append({
                'name': row['Name'],
                'off': row.get('Off'),
                'default': row.get('Default', 3),
            })
        switches = parse_file(switches_psd) or {}
        for sid, sw in switches.items():
            if not isinstance(sw, dict):
                continue
            names = sw.get('Services') or []
            start_names = sw.get('Start') or []
            if not isinstance(names, list):
                names = [names]
            if not isinstance(start_names, list):
                start_names = [start_names]
            out[sid] = {
                'kind': 'ServiceSwitch',
                'rows': [],
                'services': [
                    {'name': n, 'default': defaults.get(n, 3)} for n in names
                ],
                'start': start_names,
            }
            stats['serviceswitch'] = stats.get('serviceswitch', 0) + 1
        if all_rows:
            out['advanced-services-all-off'] = {
                'kind': 'ServiceAll',
                'rows': [],
                'services': all_rows,
            }
            stats['serviceall'] = stats.get('serviceall', 0) + 1
            akarios_rows = []
            for row in services_data.get('AkariOS') or []:
                if isinstance(row, dict) and 'Name' in row:
                    akarios_rows.append({
                        'name': row['Name'],
                        'start': row.get('Start'),
                        'default': row.get('Default', 3),
                    })
            light = [x for x in (services_data.get('Light') or []) if isinstance(x, str)]
            manual = [x for x in (services_data.get('Manual') or []) if isinstance(x, str)]
            out['advanced-services-off'] = {
                'kind': 'ServiceChoice',
                'rows': [],
                'services': all_rows,
                'akarios_rows': akarios_rows,
                'light': light,
                'manual': manual,
                'choices': [
                    {'value': 'AkariOS', 'label': 'AkariOS (as One-click, printing on Manual)'},
                    {'value': 'Light', 'label': 'Bluetooth, printing and a few more off (ZOICWARE)'},
                    {'value': 'Manual', 'label': 'Automatic services to manual (ZOICWARE)'},
                    {'value': 'Default', 'label': 'As Windows ships them'},
                ],
                'recommended': 'AkariOS',
                'default': 'Default',
                'reboot': True,
            }
            stats['servicechoice'] = stats.get('servicechoice', 0) + 1
    out['power-hibernate-off'] = {'kind': 'PowerHibernate', 'rows': []}
    stats['powerhibernate'] = stats.get('powerhibernate', 0) + 1

    # Visual effects preset: each effect's Toggle row, off mode and AkariOS pick from Effects.psd1.
    effects_psd = os.path.join(TWEAKS, 'Optimize', 'Visual effects', 'Files', 'Effects.psd1')
    ve_file = os.path.join(TWEAKS, 'Optimize', 'Visual effects', '0VisualEffects.ps1')
    if os.path.exists(effects_psd) and os.path.exists(ve_file):
        edata = parse_file(effects_psd) or {}
        ve = norm(parse_file(ve_file) or {})
        effects = []
        for ef in edata.get('Effects') or []:
            if not isinstance(ef, dict):
                continue
            row = clean_row(ef.get('Row') or {})
            if not row:
                continue
            effects.append({
                'id': ef.get('Id'),
                'off': ef.get('Off', 'Apply'),
                'akari_off': bool(ef.get('AkariOff')),
                'row': row,
            })
        choices = []
        for c in ve.get('Choices') or []:
            if isinstance(c, dict) and 'Value' in c:
                choices.append({'value': str(c.get('Value')), 'label': str(c.get('Label') or c.get('Value'))})
        if effects and choices:
            out['performance-visual-effects'] = {
                'kind': 'VisualEffectsChoice',
                'rows': [],
                'effects': effects,
                'choices': choices,
                'recommended': ve.get('Recommended'),
                'default': ve.get('Default'),
                'reboot': False,
                'explorer': True,
            }
            stats['visualeffectschoice'] = stats.get('visualeffectschoice', 0) + 1

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, 'w', encoding='utf-8') as f:
        json.dump({'tweaks': out}, f, ensure_ascii=False, separators=(',', ':'))
    actions = collect_actions()
    with open(ACTIONS_OUT, 'w', encoding='utf-8') as f:
        json.dump(actions, f, ensure_ascii=False, separators=(',', ':'))
    kinds = {}
    for v in out.values():
        kinds[v['kind']] = kinds.get(v['kind'], 0) + 1
    print('wrote', OUT, 'tweaks:', len(out), kinds)
    print('skipped:', stats)
    print('actions: opens', len(actions['opens']), 'winget tools', len(actions['winget']))


if __name__ == '__main__':
    main()
