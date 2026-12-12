from pathlib import Path
from statistics import mean
data = [{n:(float(t),int(b)) for n,t,b in (line.split() for line in Path(f'{r}.txt').read_text().splitlines())} for r in ('base-1','base-2','head-1','head-2')]
assert all(d.keys()==data[0].keys() for d in data)
for key in data[0]:
    print(key, end=' ')
    for col in range(2):
        a,b,c,d=[x[key][col] for x in data]
        v,w=mean([a,b]),mean([c,d])
        print(f'{v:.3f} {w:.3f} {w/v-1:+.1%}' if col==0 else f'{v:.0f} {w:.0f} {w/v-1:+.1%}',end=' ')
    print()
