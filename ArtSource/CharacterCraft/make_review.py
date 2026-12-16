"""Assemble actual Unity review captures; no generated or retouched game imagery."""
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
ROOT=Path(__file__).resolve().parent;QA=ROOT/'QA'
font=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',24)
small=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',20)
roles=('Player','Guard','Caster','Elder')
sheet=Image.new('RGB',(1600,1080),(37,48,58));draw=ImageDraw.Draw(sheet)
for i,role in enumerate(roles):
 pose=Image.open(QA/(role+'-Idle.png')).convert('RGB').crop((250,35,1250,1499));pose.thumbnail((390,560),Image.Resampling.LANCZOS)
 face=Image.open(QA/(role+'-face.png')).convert('RGB').crop((360,315,1165,1240));face.thumbnail((390,450),Image.Resampling.LANCZOS)
 sheet.paste(pose,(i*400+(400-pose.width)//2,50));sheet.paste(face,(i*400+(400-face.width)//2,625))
 draw.text((i*400+24,12),role,fill=(239,242,239),font=font)
sheet.save(ROOT/'unity-cast-review.jpg',quality=94)
audit=json.loads((QA/'motion-audit.json').read_text());metadata=audit['frames']
paths=sorted((QA/'Motion').glob('frame-*.png'))
if len(paths)!=len(metadata):raise RuntimeError('Motion frames and audit do not match')
frames=[];durations=[]
for index,path in enumerate(paths):
 image=Image.open(path).convert('RGB').resize((800,640),Image.Resampling.LANCZOS);overlay=ImageDraw.Draw(image)
 overlay.rounded_rectangle((16,16,290,57),radius=8,fill=(26,34,42))
 phase=metadata[index]['requested'].capitalize();speed=metadata[index]['speed']
 overlay.text((29,24),f'{phase}  |  {speed:.1f} m/s',font=small,fill=(243,243,238))
 frames.append(image)
 dt=metadata[index+1]['time']-metadata[index]['time'] if index+1<len(paths) else metadata[index]['time']-metadata[index-1]['time']
 durations.append(max(40,min(400,round(dt*1000))))
palette_source=Image.new('RGB',(1000,700))
for i,frame in enumerate(frames):palette_source.paste(frame.resize((100,100)),((i%10)*100,(i//10)*100))
palette=palette_source.quantize(colors=224)
indexed=[frame.quantize(palette=palette,dither=Image.Dither.NONE) for frame in frames]
indexed[0].save(ROOT/'walk-sprint-review.gif',save_all=True,append_images=indexed[1:],duration=durations,loop=0,disposal=2,optimize=False)
print(json.dumps({'review':str(ROOT/'unity-cast-review.jpg'),'motion':str(ROOT/'walk-sprint-review.gif'),'frames':len(frames),'durationSeconds':sum(durations)/1000}))
