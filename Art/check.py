from pathlib import Path
import json
p=Path('Veyra')
assert (p/'Assets/Deck.fbx').stat().st_size>100000
assert 'com.unity.render-pipelines.universal' in json.loads((p/'Packages/manifest.json').read_text())['dependencies']
assert (p/'Assets/Walk.cs').is_file()
assert (p/'Assets/Editor/Setup.cs').is_file()
print('Project inputs present')
