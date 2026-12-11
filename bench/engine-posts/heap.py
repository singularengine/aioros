import collections
import re
import sys

RULES = [
    ('composition (render) tree', r'Composition|Rendering\.|ReadbackData|DrawList'),
    ('property store, bindings, resources', r'PropertyStore|AvaloniaPropertyDictionary|ValueStore|ValueFrame|IValueEntry|EffectiveValue|Binding|DynamicResource'),
    ('styling', r'Styl|Selector|Activator|Setter'),
    ('event handlers, weak references, subscriptions', r'EventHandler|Weak|Subscription|Observer|Observable|Action|Func|Delegate'),
    ('controls and trees', r'^Avalonia\.(Controls|Layout|LogicalTree|VisualTree|Visual|Collections|Utilities\.SafeEnumerable|Input|Interactivity)|Classes|AvaloniaList'),
    ('text and media', r'Media|Text|Glyph|Typeface'),
    ('System (arrays, lists, strings)', r'^System\.'),
]


def load(path):
    types = {}
    for line in open(path):
        match = re.match(r'\s*([0-9a-f]+)\s+([\d,]+)\s+([\d,]+)\s+(.+)$', line)
        if match:
            types[match.group(4).strip()] = int(match.group(3).replace(',', ''))
    return types


base, kept, pages = load(sys.argv[1]), load(sys.argv[2]), int(sys.argv[3])
extra = {name: size - base.get(name, 0) for name, size in kept.items() if name != 'Free'}
total = sum(size for size in extra.values() if size > 0)
groups = collections.Counter()
for name, size in extra.items():
    if size > 0:
        groups[next((group for group, rule in RULES if re.search(rule, name)), 'other')] += size
print(f'{total / 2**20:.1f} MiB more for {pages} kept pages: {total / 2**20 / pages:.2f} MiB a page')
for group, size in groups.most_common():
    print(f'  {group}: {size / 2**20:.1f} MiB ({100 * size / total:.0f}%)')
