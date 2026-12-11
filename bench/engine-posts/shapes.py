# Whether an answer keeps the shape of the page it was posted from: its tags, attribute names and text positions, values
# masked (strict), and the same without boolean and aria attributes (loose). Input: the pairs drive.py saves with a third
# argument. A fragment of the page with holes for values can answer only a post whose shape it has.
import sys, json, collections, html.parser
BOOL = {'checked','selected','disabled','open','hidden','readonly','required','popover','inert','data-change'}
class S(html.parser.HTMLParser):
    def __init__(s, loose): super().__init__(); s.out=[]; s.inbody=False; s.loose=loose
    def handle_starttag(s, tag, attrs):
        if tag == 'body': s.inbody = True
        if s.inbody:
            names = sorted(k for k, _ in attrs if not (s.loose and (k in BOOL or k.startswith('aria-'))))
            s.out.append('<' + tag + ' ' + ' '.join(names) + '>')
    def handle_endtag(s, tag):
        if s.inbody: s.out.append('</' + tag + '>')
    def handle_data(s, d):
        if s.inbody and d.strip(): s.out.append('#')
def shape(h, loose):
    p = S(loose); p.feed(h); return '\n'.join(p.out)
saved = json.load(open(sys.argv[1]))
by = collections.defaultdict(list)
for x in saved: by[x['path']].append(x)
for path in sorted(by):
    xs = by[path]
    for loose in (False, True):
        g = shape(xs[0]['get'], loose)
        same = sum(1 for x in xs if shape(x['answer'], loose) == g)
        shapes = collections.Counter(shape(x['answer'], loose) for x in xs)
        print(f"{path} {'ignoring boolean/aria attributes' if loose else 'strict'}: posts={len(xs)} same-as-get={same} distinct={len(shapes)}")
