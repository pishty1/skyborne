"""Render a distant steam whistle, exhaust pulses and rail joints for the crossing."""
from math import sin, exp, tau
import random, wave, struct
from pathlib import Path

rate=22050
rng=random.Random(244)
samples=[]
phase=rumble=hiss=0
for i in range(rate*11):
    t=i/rate
    u=max(0,t-2.24)
    phase+=tau*264/rate*(1-.076*exp(-u*20)-.012*max(0,u-.62)+.002*sin(t*19))
    env=(1-exp(-u*16))*exp(-max(0,u-.54)*6)
    rumble=.962*rumble+.038*rng.uniform(-1,1)
    hiss=.7*hiss+.3*rng.uniform(-1,1)
    whistle=env*(.24*sin(phase)+.13*sin(phase*1.207)+.095*sin(phase*1.51)+.046*sin(phase*2.012)+.12*hiss)
    chuff=exp(-18*(t%.179))*(rumble*1.2+.28*hiss)
    joint=sum(exp(-39*((t-offset)%.68)) for offset in (0,.134))
    clank=joint*(.11*sin(428*t)+.09*sin(876*t)+.18*hiss)
    sound=(whistle+chuff+clank+.44*rumble)*min(1,t, max(0,(10.5-t)*.28))
    samples.append(sound)
with wave.open(str(Path(__file__).resolve().parents[2]/'Assets/Resources/Arrival/UpperLine.wav'),'wb') as out:
    out.setparams((1,2,rate,0,'NONE',''))
    for lag,gain in ((.243,.21),(.41,.12)):
        for i in range(int(lag*rate),len(samples)):
            samples[i]+=samples[i-int(lag*rate)]*gain
    out.writeframes(b''.join(struct.pack('<h',int(max(-1,min(1,s))*30000)) for s in samples))
