"""Check the recorded Unity road rig. Run after ArrivalReview.Run -recordRoadOpening."""
import csv
from pathlib import Path
import sys


def check(path):
    with path.open() as stream:
        rows = [{k: float(v) for k, v in row.items() if k != 'stage'}
                for row in csv.DictReader(stream) if row['stage'] == 'Arrival']
    assert len(rows) > 500 and rows[-1]['seconds'] >= 39, 'Incomplete drive capture'
    cut = next(i for i, r in enumerate(rows) if r['height'] < 1.5)
    approach, seated = rows[:cut], rows[cut:]
    landing = seated[0]['seconds']
    assert 14 <= landing <= 15, 'Unexpected seat transition'
    assert abs(approach[-1]['trail']-1.65) < .01 and abs(approach[-1]['height']-2.02) < .01
    assert all(abs(r['height']-1.13) < .002 and abs(r['trail']-.15) < .002 for r in seated)
    assert all(abs((r[k]+180)%360-180)<.1 for r in rows for k in ('roll','yaw')), 'Forced turn or bank'
    for a,b in zip(approach,approach[1:]):
        for k in ('trail','height','pitch'):
            assert a[k] >= b[k]-.001, f'Reversal in {k}'
        # During descent the car travels at a constant 7.25 m/s. Derive simulation
        # time from its progress to avoid attributing encoder jitter to the rig.
        dt = (b['road']-a['road'])/7.25
        assert a['trail']-b['trail'] <= 2.6*dt+.001, 'Closing too fast'
        assert a['height']-b['height'] <= 1.56*dt+.001, 'Dropping too fast'
        assert a['pitch']-b['pitch'] <= 3.36*dt+.001, 'Pitch change too fast'
    assert all(b['road']>=a['road']-.001 for a,b in zip(rows,rows[1:])), 'Car rolled back'
    stop = next(r['seconds'] for r in rows if r['road'] >= 101.999)
    assert 37.8 <= stop <= 39 and abs(rows[-1]['road']-102)<.001
    for k in ('trail','height','pitch'):
        speeds = [abs(b[k]-a[k])*7.25/(b['road']-a['road'])
                  for a,b in zip(approach,approach[1:]) if b['road']-a['road']>.04]
        print(f'{k} peak {max(speeds):.2f} {"deg/s" if k=="pitch" else "m/s"}')
    print(f'PASS {len(rows)} samples, seated at {landing:.2f}s, stopped at {stop:.2f}s')


if __name__ == '__main__':
    check(Path(sys.argv[1]) if len(sys.argv)>1 else Path('Builds/QA/Arrival/RoadTake/motion.csv'))
