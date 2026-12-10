import sys
from PIL import Image
R='/home/claude/aditya3815/arrows/Docs/img/references/'
ref={'show':'B · Matte Cables@2x.png','dog':'Shape level · Dog@2x.png','heart':'Shape level · Heart@2x.png'}[sys.argv[1]]
a=Image.open(R+ref).convert('RGB').crop((40,468,740,1168)); b=Image.open(sys.argv[2]).convert('RGB')
im=Image.new('RGB',(1400,700)); im.paste(a,(0,0)); im.paste(b,(700,0)); im.save(sys.argv[3])
