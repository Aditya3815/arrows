"""Summarises failing NoCableThroughBody cases from Logs/editmode.xml (mirror) by failure kind."""
import xml.etree.ElementTree as ET, re, collections, sys
t = ET.parse(sys.argv[1] if len(sys.argv) > 1 else r'D:\ArrowBatch\Logs\editmode.xml')
c = collections.Counter(); ex = {}
for tc in t.iter('test-case'):
    if tc.get('result') == 'Failed':
        m = tc.find('.//message'); txt = m.text if m is not None else ''
        mm = re.search(r'cable (\d+) passes through cable (\d+) at t=(\d+) ms: (.*?)\. A:', txt)
        kind = re.sub(r'[\d\.]+', '#', mm.group(4)) if mm else txt[:80]
        c[kind] += 1; ex.setdefault(kind, []).append(txt[:520])
for k, v in c.most_common():
    print(v, k)
    for e in ex[k][:3]: print('   ', e)
