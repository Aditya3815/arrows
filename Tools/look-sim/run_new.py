import json,copy,sys
import sim
from PIL import Image
def cfg_new():
    c=copy.deepcopy(sim.CFG)
    c.update(HeadLenOverD=1.4,HeadWidthOverD=1.2,StepRatio=1.0,CollarFrac=0.52,TipRatio=0.05,RingStep=0.0625,HeadFlatten=0.42, ShadowOfR=1.0, shadow_alpha=0.44, groove=False, CornerSlack=0.05)
    c['flat']=dict(b0=0.10,b1=0.62,soft=0.05,mix=0.21)
    c['metal'].update(mode=2, grad=dict(dark=(0.43,0.455,0.49),light=(0.885,0.895,0.915),outline=(0.17,0.19,0.23),power=30.0,spec=0.0))
    c['metal'].update(e0=0.22,e1=0.93)
    return c
if __name__=='__main__':
    key=sys.argv[1]
    cols={'show':['#5b9690','#c9a44c','#c76a52','#7189ae','#5b9690','#d8d2c4','#c9a44c','#7189ae','#d8d2c4','#c76a52','#5b9690']}
    path={'show':'Assets/Arrows/Data/levels-showcase.json','dog':'Assets/Arrows/Data/levels-shape.json','heart':'Assets/Arrows/Data/levels-shape.json'}[key]
    lv=json.load(open('/home/claude/aditya3815/arrows/'+path))
    lv=lv[{'show':0,'heart':0,'dog':1}[key]]['level']
    ramp={'dog':['#e2c470','#c8a44c','#b0883c','#926f32'],'heart':['#e4977e','#ca6e56','#b6563f']}
    cl=cols['show'] if key=='show' else [ramp[key][i%len(ramp[key])] for i in range(len(lv['arrows']))]
    im=sim.render(lv,cl,cfg_new()); Image.fromarray(im).save(sys.argv[2])
