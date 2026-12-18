"""Synthesize the two-strike platform bell. Run from any directory with Python 3."""
from array import array
from math import exp, sin, tau
from pathlib import Path
import sys
import wave

rate = 24000
partials = ((388,.36,1.13), (793,.26,1.33), (1058,.125,.93),
            (1652,.12,.61), (2231,.08,.41), (3087,.041,.21))
def strike(t):
    if t < 0:
        return 0
    return min(1,t*270) * sum(a*exp(-t/decay)*sin(tau*f*t) for f,a,decay in partials)

samples = array('h')
for i in range(rate*4):
    t=i/rate
    gain=min(1,(4-t)*4)
    samples.append(round((strike(t)+.63*strike(t-.385))*gain*23000))
if sys.byteorder!='little':
    samples.byteswap()
out=Path(__file__).resolve().parents[2]/'Assets/Resources/Arrival/PlatformBell.wav'
with wave.open(str(out),'wb') as wav:
    wav.setparams((1,2,rate,0,'NONE','not compressed'))
    wav.writeframes(samples.tobytes())
