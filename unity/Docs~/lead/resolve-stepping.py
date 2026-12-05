# Resolve Stepping.cs conflicts between slices that each wire their own phase stubs.
# Per hunk, line by line: keep the side that is not a NotImplementedException stub; refuse anything else.
import sys, re
p = sys.argv[1]
s = open(p, encoding='utf-8', newline='').read()
nl = '\r\n' if '\r\n' in s else '\n'
lines = s.split(nl); out = []; i = 0
stub = 'throw new System.NotImplementedException()'
while i < len(lines):
    if not lines[i].startswith('<<<<<<< '): out.append(lines[i]); i += 1; continue
    j = lines.index('=======', i); k = next(x for x in range(j, len(lines)) if lines[x].startswith('>>>>>>> '))
    ours, theirs = lines[i+1:j], lines[j+1:k]
    assert len(ours) == len(theirs), ('uneven hunk', i)
    for a, b in zip(ours, theirs):
        na = re.sub(r'\s+', ' ', a.split('=>')[0]); nb = re.sub(r'\s+', ' ', b.split('=>')[0])
        assert na == nb, ('different stubs', a, b)
        if a == b: out.append(a)
        elif stub in a and stub not in b: out.append(b)
        elif stub in b and stub not in a: out.append(a)
        else: raise SystemExit('both sides wired differently: ' + a + ' | ' + b)
    i = k + 1
open(p, 'w', encoding='utf-8', newline='').write(nl.join(out))
print('resolved', p)
