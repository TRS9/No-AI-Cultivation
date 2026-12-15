from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import json,shutil
ROOT=Path(__file__).resolve().parents[2];QA=Path(__file__).parent/'QA';previous=ROOT/'ArtSource/CharacterCraft/QA'
font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',25)
canvas=Image.new('RGB',(1800,790),(20,31,39));draw=ImageDraw.Draw(canvas)
for i,(file,label) in enumerate((('gameplay-front','Front — live Unity lighting'),('gameplay-face','Face — iris and collar details'),('gameplay-back','Back — layered hair and robe'))):
 im=Image.open(QA/(file+'.png')).convert('RGB');im.thumbnail((584,710));canvas.paste(im,(i*600+(600-im.width)//2,60));draw.text((i*600+18,17),label,font=font,fill=(226,235,232))
canvas.save(QA/'character-review.jpg',quality=94)
frames=[]
for file in sorted((previous/'Motion').glob('frame-*.png')):
 im=Image.open(file).convert('RGB');im.thumbnail((800,640));frames.append(im)
audit=json.loads((previous/'motion-audit.json').read_text());times=[x['time'] for x in audit['frames']];duration=max(60,round((times[-1]-times[0])*1000/(len(frames)-1)))
frames[0].save(QA/'walk-sprint-review.gif',save_all=True,append_images=frames[1:],duration=duration,loop=0,optimize=False)
shutil.copy2(previous/'motion-audit.json',QA/'motion-audit.json')
print(json.dumps({'review':'character-review.jpg','motion_frames':len(frames),'recorded_seconds':round(times[-1]-times[0],3),'frame_interval_ms':duration}))
