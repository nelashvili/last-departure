from pathlib import Path
p=Path('Veyra/Assets/Vista')
for f in ['Departure.cs','Story.cs','Interface.cs','Traffic.cs']:
 assert (p/f).exists(), f
s=(p/'Story.cs').read_text()
for word in ['Ryn','courier','archive','freighter','debt','evacuation']:
 assert word in s,word
print('Story inputs ready')
