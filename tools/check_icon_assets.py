#!/usr/bin/env python3
"""Check that the stable product icon includes a portable window image and a multi-size Windows icon."""
from pathlib import Path
import struct
root=Path(__file__).resolve().parents[1]
a=root/'src/VisualReports.Designer.Avalonia/Assets'
png=(a/'VisualReports.png').read_bytes()
assert png[:8]==b'\x89PNG\r\n\x1a\n', 'Invalid window icon PNG header'
w,h=struct.unpack('>II',png[16:24]);assert w==h==256, (w,h)
ico=(a/'VisualReports.ico').read_bytes(); reserved,typ,count=struct.unpack('<HHH',ico[:6]); assert reserved==0 and typ==1 and count>=5
sizes=set()
for i in range(count):
    width,height,*_=struct.unpack('<BBBBHHII',ico[6+i*16:6+(i+1)*16]);sizes.add((width or 256,height or 256))
assert {(16,16),(32,32),(48,48),(256,256)}<=sizes, sizes
source=(a/'VisualReports.svg').read_text()
assert '<svg' in source and 'VISUAL REPORTS' not in source
print('PASS: stable product icon PNG 256px; Windows ICO sizes '+', '.join(str(x[0]) for x in sorted(sizes)))
