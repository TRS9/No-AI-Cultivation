"""Deterministic seamless stems. Run with numpy from the Unity project root."""
from pathlib import Path
import numpy as np
import wave
root = Path("Assets/_Project/Audio/Soundscape")
root.mkdir(parents=True,exist_ok=True)
rng = np.random.default_rng(76332)
rate = 24000
def begin(length):
    global t, f
    t = np.arange(round(length*rate))/rate
    f = np.fft.rfftfreq(len(t), 1/rate)
def noise(center, width):
    a = rng.standard_normal(f.size)+1j*rng.standard_normal(f.size)
    y = np.fft.irfft(a*np.exp(-.5*((f-center)/width)**2))
    return y / np.std(y)
def tone(hz):
    return np.sin(2*np.pi*hz*t)
def transient(start, decay):
    d = (t-start)%(len(t)/rate)
    return (1-np.exp(-1500*d))*np.exp(-d/decay)
def save(name,y):
    # Centre at DC, moderate peaks; in-engine mix controls relative gain.
    y = y - y.mean()
    with wave.open(str(root/("SFX_"+name+".wav")),"wb") as w:
        w.setparams((1,2,rate,len(y),"NONE",""))
        w.writeframes((y/max(abs(y))*21800).astype('<i2').tobytes())
begin(16)
wind = noise(210,144)*(.7+.24*tone(.1875)+.1*tone(.3125))+.24*noise(620,220)
save("Ridge",wind+.08*noise(522,8)*(.5+.5*tone(.125)))
save("Hollow",noise(147,50)*.5+noise(358,88)*.12+sum(transient(p,.35)*(.48*tone(895)+tone(1260)) for p in (1,5.1,5.4,11.4)))
birds = .3*wind + .19*noise(1570,750)
for start in (2,2.24,2.49,7,9,9.37,13.2):
    d = t-start
    birds += .35*np.exp(-((d-.05)/.048)**2)*np.sin(2*np.pi*d*(rng.uniform(1800,2510)+1400*d+28*np.sin(d*104)))
save("Canopy",birds)
save("Shore",(.4*wind+.25*noise(830,540)+.12*noise(3000,900))*(.8+.3*tone(.25)+.12*tone(.4375)))
begin(4)
save("Kiln",noise(164,90)+.22*noise(1100,650)+.45*sum(transient(rng.uniform(0,4),.014)*noise(2400,1510) for _ in range(24)))
save("Mill",(.35*noise(380,225)+.27*tone(87)+.09*tone(174))*(.72+.24*tone(1.5))+sum(transient(p,.059)*(noise(300,90)+.45*tone(190)) for p in np.arange(0,4,.5)))
save("Still",.5*noise(540,327)+.22*tone(196)*(.8+.2*tone(2.5))+.15*tone(294)+sum(.42*transient(p,.07)*tone(round(rng.uniform(515,1100))) for p in rng.uniform(0,4,36)))
begin(.36)
for name,body,crunch in (("StepRock",221,2100),("StepLeaf",104,3560),("StepWood",154,990)):
    a = transient(.01,.033)*(tone(body)+noise(body,62)*.7)+transient(.077,.024)*noise(body*1.6,130)*.49
    a += noise(crunch,927)*transient(.017,.068)*(.72 if name=="StepLeaf" else .22)
    save(name,a*np.minimum(1,t/.005)*np.clip((.36-t)/.03,0,1))
