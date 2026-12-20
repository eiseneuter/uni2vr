# Collects every English text the user can see, in a fixed order: src/lang/en.txt. The other languages follow it line by line.
import re, io, os, sys
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src')
def rd(p): return io.open(os.path.join(root, p), encoding='utf-8-sig').read()
out = []
def add(s):
    s = s.replace('\\"', '"')
    if s and s not in out and re.search('[A-Za-z]{2}', s) and not re.fullmatch(r'[A-Z0-9]{1,3}|F\d+|Num .*|[LR][BT3]|Start|Back|SMAA|FXAA|HUD|D-Pad|GUVR', s): out.append(s)
STR = r'"((?:[^"\\]|\\.)*)"'
o = rd('shared/Options.cs'); o = o[o.index('protected void Build()'):]
for m in re.finditer(r'\b(Add|Tab|Group|Note|Section|Button|Choice|Toggle|Slider|Pair|Effect)\((.*?)\);', o):
    args = re.findall(STR, m.group(2)); k = m.group(1)
    if k in ('Add', 'Tab', 'Group', 'Note', 'Section'): add(args[0]); continue
    if k == 'Button': add(args[0]); add(args[1]); continue
    if k == 'Effect': add(args[0]); add(args[-1]); continue
    if not m.group(2).startswith('"'): [add(a.split('|', 1)[-1]) for a in args if ' ' in a]; continue   # label from a list: only the texts
    if k == 'Toggle': add(args[0]); add(args[3]); continue
    if k == 'Slider': add(args[0]); add(args[-1]); continue
    if k == 'Choice': add(args[0]); add(args[3]); [add(a.split('|', 1)[1]) for a in args[4:] if '|' in a]; continue
    if k == 'Pair': add(args[0]); add(args[5]); [add(a.split('|', 1)[1]) for a in args[6:] if '|' in a]; continue
for a in re.findall(STR, o[o.index('string[] fx'):o.index('foreach (string s in fx)')]): add(a.split('|')[1])
add('Off'); add('On'); add('Game Default')
b = rd('managed/Bindings.cs')
for name in ('Shown', 'Pad', 'SticksShown', 'Combo', 'Switch'):
    m = re.search(r'\b' + name + r' = \{(.*?)\};', b, re.S)
    for a in re.findall(STR, m.group(1)): add(a.split('|')[-1])
for m in re.finditer(r'Put\(l, "[^"]*", "([^"]*)"', b): [add(x) for x in m.group(1).split('_')]
for f in ('managed/Menu.cs', 'managed/Guvr.cs', 'managed/Controls.cs', 'app/Main.cs', 'app/Profile.cs', 'app/Grid.cs', 'app/Engine.cs', 'app/Voice.cs'):
    t = rd(f)
    for m in re.finditer(r'(?:Lang\.[TF]|Toast|Restart\([^,]*,|Style\([^,]*,|Tell\([^,]*,|Choice)\(?\s*' + STR, t): add(m.group(1))
    for m in re.finditer(r'(?:aimWhy = |return |\? |: )' + STR, t):
        s = m.group(1)
        if ' ' in s and re.match('[A-Z(]', s) and f != 'managed/Guvr.cs' or s.startswith(('GUVR currently', 'Uni2VR currently')): add(s)
    for m in re.finditer(r'guvr_status\(' + STR, t): add(m.group(1))
for m in re.finditer(r'Status\(' + STR, rd('loader/loader.cpp')): add(m.group(1))
for m in re.finditer(r'guvr_status\(' + STR, rd('core/core.cpp')): add(m.group(1))
m = re.search(r'const string Help = ' + STR, rd('app/Main.cs')); add(m.group(1))
for s in ('uses Direct3D 11',): add(s)
out = [s for s in out if not s.startswith(('NEED_', 'NO_PLAYER')) and s not in ('VR active (', 'VR  ')]
io.open(os.path.join(root, 'lang', 'en.txt'), 'w', encoding='utf-8', newline='\n').write('\n'.join(out) + '\n')
print(len(out))
