"""2048 atlas: where every island sits (pixels, y down). r=(x,y,w,h)."""
N=2048
R={}
def put(n,x,y,w,h): R[n]=(x,y,w,h)
put('body',0,0,1296,1296)
x=1300
for n in ('P9','P8','P7','P6','P3'): put(n,x,2,147,1292); x+=149
x=2
for n in ('S1','S7','S9','T1','T3','T6'): put(n,x,1300,176,744); x+=179
# x now 1076; right lower block 972 x 748
put('billU',1078,1300,300,440); put('billL',1078,1744,300,300)
put('cov1',1382,1300,128,300); put('cov2',1512,1300,128,300); put('scap1',1642,1300,150,360); put('scap2',1794,1300,150,360)
put('eye',1946,1300,100,100); put('mouth',1946,1402,100,130); put('skin',1946,1534,100,126)
put('cov3',1382,1604,100,170); put('cov4',1484,1604,100,170); put('cov5',1586,1662,90,110)
put('hack1',1678,1664,90,210); put('hack2',1770,1664,90,210); put('hack3',1862,1664,90,210); put('hack4',1954,1664,90,210)
put('bris1',1382,1778,72,130); put('bris2',1456,1778,72,130); put('shag1',1530,1778,72,266); put('shag2',1604,1778,72,266)
put('tarsus',1382,1912,146,132); put('toe',1678,1878,180,82); put('claw',1678,1962,180,82); put('small',1860,1878,186,166)
def uv(n,u,v):
    """u,v 0..1 inside the island (v down) -> texture coordinates with v up"""
    x,y,w,h=R[n]; return (x+.5+u*(w-1))/N,1-(y+.5+v*(h-1))/N
if __name__=='__main__':
    import itertools
    for (a,p),(b,q) in itertools.combinations(R.items(),2):
        if p[0]<q[0]+q[2] and q[0]<p[0]+p[2] and p[1]<q[1]+q[3] and q[1]<p[1]+p[3]: print('overlap',a,p,b,q)
    for a,p in R.items():
        if p[0]+p[2]>N or p[1]+p[3]>N: print('outside',a,p)
    print('used %.2f'%(sum(p[2]*p[3] for p in R.values())/N/N))
