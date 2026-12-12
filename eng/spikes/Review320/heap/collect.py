import subprocess as sp, sys
for m in sys.argv[1:]:
    with sp.Popen(['dotnet','bin/Release/net10.0/Stress.dll',m,'64'],stdin=sp.PIPE,stdout=sp.PIPE,text=True) as proc:
        for line in proc.stdout:
            print(line,flush=True,end='')
            if line.startswith('ready '): break
        else: raise ValueError(proc.wait())
        try:
            sp.run(['dotnet-gcdump','collect','-p',str(proc.pid),'-o',m+'.gcdump','-t','75'],check=True)
        finally:
            proc.stdin.write('\n');proc.stdin.flush()
        print(proc.stdout.read(),end='',flush=True)
        assert proc.wait()==0
    with open(m+'.txt','w') as f:
        sp.run(['dotnet-gcdump','report',m+'.gcdump'],stdout=f,check=True)
