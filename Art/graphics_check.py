from pathlib import Path
p=Path('Veyra/Assets')
scene=(p/'Look.unity').read_text()
assert 'ReflectionProbe:' in scene
assert 'm_AdditionalLightShadowsSupported: 1' in (p/'DeckPipeline.asset').read_text()
assert 'ScreenSpaceAmbientOcclusion' in (p/'DeckRenderer.asset').read_text()
for name in ['Gunmetal','Deckplate','Ceramic']:
 m=(p/'Surface'/f'{name}.mat').read_text()
 assert '_NORMALMAP' in m and '_METALLICSPECGLOSSMAP' in m
print('PASS: reflection probe, shadows, ambient occlusion, mapped materials')
