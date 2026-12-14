import csv,math,statistics as st,collections
def read(file):return list(csv.DictReader(open('results/'+file+'.csv',encoding='utf-8-sig')))
events=read('events'); games=read('matches');samples=read('tracks')
def med(l):return round(st.median(l),3) if l else '-'
for skip in ([],['A4']):
 g=[m for m in games if m['game'] not in skip]
 print('n',len(g),*[med([float(e[k]) for e in g]) for k in ('seconds','firstArrest','sight')])
 for a in ['window','bar','slide']:
  s=[e for e in events if e['game'] not in skip and e['action']==a]
  n=[e for e in s if float(e['gapBefore'])<8]
  for arr in [s,n]:
   print(a,len(arr), 'median gap',med([float(e['gapBefore']) for e in arr]),'gap+2',med([float(e['gapAfter2s']) for e in arr if e['gapAfter2s']]), 'caught2',sum(float(e['nextArrestSeconds'] or 999)<2 for e in arr), 'caught5',sum(float(e['nextArrestSeconds'] or 999)<=5 for e in arr),'increased',sum(float(e['gapAfter2s'] or 0)>float(e['gapBefore']) for e in arr))
x=[e for e in events if e['action']=='arrest']
for name,box in [('cafe',(14,36,-8,11)),('terrace',(16,23,-8,0)),('market',(-36,-17,-17,14)),('park',(-14,14,-16,18)),('station',(-18,18,-34,-16)),('garage',(15,36,18,38)),('home',(-12,12,19,40))]:
 a,b,c,d=box
 tot=[i for i in x if a<=float(i['x'])<=b and c<=float(i['z'])<=d]
 print(name,len(tot),[e['game'] for e in tot])
for g in games:
 rows=[e for e in samples if e['game']==g['game'] and e['state']=='P' and 32<=float(e['x'])<=36 and 2<=float(e['z'])<=5]
 if rows:print(g['game'],len(rows),rows[0]['seconds'],rows[-1]['seconds'])
