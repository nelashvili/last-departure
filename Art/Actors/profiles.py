"""Author the Veyra cast. Use ara3d 0.29.0 to export the profiles as GLB without clips."""
import json
from pathlib import Path
root=Path(__file__).parent/'profiles'
def actor(name,gender,age,hair,top,tint,acc='',*,coat='none',bottom='cargo_pants',eyes='brownlight',hairTint='#ffffff',skin='auto',race=(0,0,1),build=.48,**extras):
    primary=coat if coat!='none' else top
    styles={primary:dict(color='#'+tint,color2='#55483c'),
            bottom:dict(color='#313942',color2='#232329'),
            }
    if coat!='none':styles[top]=dict(color='#343536')
    if top in ['fatigue_shirt','uniform_shirt','uniform_shirt_long']:styles[top]['pattern']='solid'
    p=dict(name=name,gender=gender,ageYears=age,hair=hair,top=top,eyebrows='eyebrow001' if gender else 'eyebrow005',eyelashes='none' if gender else 'eyelashes01',eyes=eyes,weight=build,
           african=race[0],asian=race[1],caucasian=race[2],hairTint=hairTint,skin=skin,outfit='none',jacket=coat,
           bottom=bottom,shoes='combat_boots',accessories=acc.split(),garmentStyles=styles,
           detail='medium' if name.startswith('ref') else 'high',rig='game',restPose='T',
           faceShapes=True,speechShapes=True,teeth='teeth_base',tongue=True,faceBones=True,**extras)
    (root/(name+'.json')).write_text(json.dumps(dict(kind='ara-character',version=1,params=p),indent=2)+'\n')
actor('talla',0,36,'ponytail01','uniform_shirt','b4562a','utility_belt earpiece watch',coat='racing_jacket_long',race=(.1,.19,.71),hairTint='#765341',skinTint='#edc4a1',makeup=.07)
actor('sava',0,62,'toigo_inverted_bob','silk_blouse','262832','fine_pendant',coat='overcoat',eyes='grey',earrings='pearl_drops',earringMetal='gold',makeup=.47)
actor('ivo',1,61,'none','fatigue_shirt','664434','utility_belt',facialHair='none',coat='biker_vest',race=(0,.77,.23),build=.59)
actor('officer',1,48,'short04','uniform_shirt_long','253145','beret utility_belt epaulette_accent earpiece',eyes='darkbrown',race=(.91,0,.09),bottom='uniform_trousers',muscle=.67)
actor('ryn',0,30,'elvs_reverse_french_braid_bun','scrub_top','cdc3ad','stethoscope medical_emblem earpiece',race=(.94,0,.06),eyes='darkbrown',hairTint='#42291c')
actor('courier',1,23,'short02','techwear_jacket','b5afa2','belt',eyes='bluegreen',build=.37,skin='young_caucasian_male2',facialHair='stubble',beardColor='#78573d')
actor('mira',0,12,'ponytail01','oversized_tee','cda652','',hairTint='#634437',bottom='baggy_jeans',race=(.11,.2,.69))
actor('ref1',1,64,'short02','tunic','534941','neck_scarf',coat='overcoat',build=.61,facialHair='none')
actor('ref2',0,39,'rehmanpolanski_hair_bun_brown','tunic','763e39','neck_scarf',race=(0,.92,.08))
actor('ref3',1,30,'short01','techwear_jacket','334550','earpiece',race=(.95,0,.05),build=.39)
actor('ref4',0,25,'braid01','uniform_shirt_long','465564','watch belt',eyes='grey',hairTint='#845238')
actor('ref5',1,34,'short03','fatigue_shirt','706445','watch utility_belt',facialHair='stubble')
actor('ref6',0,45,'afro01','camp_shirt','ad754e','fine_pendant',coat='biker_vest',race=(.84,0,.16))
