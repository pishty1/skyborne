"""Render the incoming cable and the vestibule gate from the project root."""
from array import array
import math
from pathlib import Path
import random
import sys
import wave

OUT = Path(__file__).resolve().parents[2] / 'Assets/Resources/Arrival'
RATE = 24000
TAU = math.tau

def smooth(x):
    x = max(0, min(1, x))
    return x*x*(3-2*x)

def knock(t, modes):
    if t < 0:
        return 0
    return min(1,t*800) * sum(gain*math.exp(-t/decay)*math.sin(TAU*hz*t)
                                for hz, gain, decay in modes)

def brakes():
    rng = random.Random(319)
    samples = []
    low = edge = shaft = rail = 0
    for i in range(int(5.1*RATE)):
        t = i/RATE
        speed = 1-smooth((t-.3)/3.8)
        noise = rng.uniform(-1,1)
        low += .07*(noise-low)
        edge += .34*(noise-edge)
        shaft += (37+speed*35)/RATE
        rail += (4.2+speed*9.1)/RATE
        judder = (.5+.5*math.cos(TAU*rail))**8
        rolling = (.12*math.sin(TAU*shaft)+.046*math.sin(TAU*2*shaft) +
                   .28*low + .19*(edge-low)*judder)
        lining = smooth((t-.8)/1.15)*(1-smooth((t-2.65)/1.36))
        scrape = lining*(.055*math.sin(TAU*(283*t+4.3*math.sin(2.7*t)))+.16*(edge-low))
        stop = knock(t-4.13,[(98,.18,.13),(184,.09,.10),(529,.06,.074)])
        settle = knock(t-4.32,[(129,.12,.094),(374,.055,.07)])
        samples.append(rolling*smooth(t/.24)*speed+scrape+stop+settle)
    return samples

def latch():
    rng = random.Random(819)
    samples = []
    smooth_noise = 0
    for i in range(int(.89*RATE)):
        t = i/RATE
        smooth_noise += .23*(rng.uniform(-1,1)-smooth_noise)
        slide = .32*smooth(t/.025)*(1-smooth((t-.095)/.14))*smooth_noise
        pin = knock(t-.04,[(722,.13,.023),(1317,.07,.042)])
        gate = knock(t-.229,[(197,.17,.12),(388,.13,.087),(781,.05,.085)])
        catch = knock(t-.308,[(284,.10,.09),(938,.05,.055)])
        samples.append(slide+pin+gate+catch)
    return samples

def save(name, samples):
    peak = max(abs(x) for x in samples)
    pcm = array('h',(round(18100*x/peak) for x in samples))
    if sys.byteorder!='little':
        pcm.byteswap()
    with wave.open(str(OUT/(name+'.wav')),'wb') as out:
        out.setparams((1,2,RATE,0,'NONE','not compressed'))
        out.writeframes(pcm.tobytes())

if __name__ == '__main__':
    save('FerryBrakes',brakes())
    save('FerryLatch',latch())
