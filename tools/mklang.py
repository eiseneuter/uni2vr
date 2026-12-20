# src/lang/<code>.txt: "line|text", the line of src/lang/en.txt it translates. Missing lines stay English. Writes src/shared/LangData.cs.
import io, os, sys
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src')
def lines(c): return io.open(os.path.join(root, 'lang', c + '.txt'), encoding='utf-8-sig').read().rstrip('\n').split('\n')
def lit(s): return '"' + s.replace('\\n', '\0').replace('\\', '\\\\').replace('"', '\\"').replace('\0', '\\n') + '"'
en = lines('en'); codes = [f[:-4] for f in sorted(os.listdir(os.path.join(root, 'lang'))) if f.endswith('.txt') and f != 'en.txt']
out = ['// written by tools\\mklang.py from src\\lang: change the text files, not this one', 'namespace GUVR', '{', '    static partial class Lang', '    {']
bad = 0
for c in codes:
    t = ['='] * len(en)
    for l in lines(c):
        if not l.strip(): continue
        n, x = l.split('|', 1); n = int(n)
        if not 0 < n <= len(en) or t[n - 1] != '=': print('%s: line %d wrong or twice' % (c, n)); bad = 1; continue
        t[n - 1] = x.strip()
        if en[n - 1].count('{0}') != x.count('{0}'): print('%s:%d placeholder' % (c, n)); bad = 1
    out.append('        static readonly string[] ' + c.capitalize() + ' = {'); out += ['            ' + lit(a) + ', ' + lit(b) + ',' for a, b in zip(en, t) if b != '=' and b != a]; out.append('        };')
out.append('        static string[] Table(string c) { switch (c) { ' + ' '.join('case "%s": return %s;' % (c, c.capitalize()) for c in codes) + ' } return null; }')
out += ['    }', '}']
io.open(os.path.join(root, 'shared', 'LangData.cs'), 'w', encoding='utf-8').write('\n'.join(out) + '\n'); print('languages:', ' '.join(codes)); sys.exit(bad)
