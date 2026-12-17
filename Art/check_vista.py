from pathlib import Path
a=Path('Veyra/Assets')
v=(a/'Vista/Overlook.unity').read_text()
for item in ['Transit ring','Service bridge','Window barrier','Freighter','Lens','Walk']:
    assert item in v,item
assert v.count('BoxCollider:')>=5
assert 'Overlook.unity' in (a/'Editor/Observatory.cs').read_text()
assert 'KeyCode.Tab' in (a/'Vista/Departure.cs').read_text()
print('PASS: view, geometry, traffic, collision and level selection')
