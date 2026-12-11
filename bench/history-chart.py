"""Draws Aioros's performance history (bench/history.json) as an SVG of small multiples, one panel per method.

The methods measure different things on different runs, so no two share an axis: the cross-framework run as each stack's
requests per second relative to Aioros's in that same run, the regression bench as Lumen's throughput chained from one
version to the next, and the off-plan crawl in its own units. A version a method did not measure is marked, never drawn.

usage: python3 -I bench/history-chart.py [bench/history.json] [docs/benchmarks/history.svg]
"""

import json
import math
import os
import sys
from xml.sax.saxutils import escape

here = os.path.dirname(os.path.abspath(__file__))
source = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, 'history.json')
target = sys.argv[2] if len(sys.argv) > 2 else os.path.join(here, '..', 'docs', 'benchmarks', 'history.svg')
history = json.load(open(source))
versions = history['versions']

WIDTH, PANEL_W, PANEL_H, GAP, TOP = 960, 440, 230, 40, 88
INK, MUTED, GRID, AIOROS, OTHER = '#1f2328', '#656d76', '#d8dee4', '#7c3aed', '#94a3b8'
out = []


def text(x, y, value, size=12, fill=INK, anchor='start', weight='normal'):
    out.append(f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" fill="{fill}" text-anchor="{anchor}" font-weight="{weight}">{escape(str(value))}</text>')


def line(x1, y1, x2, y2, stroke=GRID, width=1, dash=None):
    extra = f' stroke-dasharray="{dash}"' if dash else ''
    out.append(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="{stroke}" stroke-width="{width}"{extra}/>')


def panel_frame(x, y, title, method):
    text(x, y, title, 14, weight='bold')
    text(x, y + 17, method, 11, MUTED)
    return y + 34


def stacks_panel(x, y):
    entry = next((v for v in versions if 'stacks' in v), None)
    top = panel_frame(x, y, 'Against other stacks', f'{history["methods"]["stacks"]["label"]}; ratio to Aioros in the same run')
    if entry is None:
        text(x, top + 20, 'not measured', fill=MUTED)
        return
    rps = entry['stacks']['rps']
    geo = {stack: math.exp(sum(math.log(value) for value in values) / len(values)) for stack, values in rps.items()}
    ratios = sorted(((stack, geo[stack] / geo['Aioros']) for stack in geo), key=lambda item: -item[1])
    bar_x, bar_w, row = x + 110, PANEL_W - 170, (PANEL_H - 40) / len(ratios)
    for i, (stack, ratio) in enumerate(ratios):
        cy = top + i * row
        text(bar_x - 8, cy + row * 0.62, stack, 12, anchor='end')
        width = bar_w * ratio
        out.append(f'<rect x="{bar_x:.1f}" y="{cy + row * 0.18:.1f}" width="{max(width, 1):.1f}" height="{row * 0.64:.1f}" fill="{AIOROS if stack == "Aioros" else OTHER}"/>')
        text(bar_x + width + 6, cy + row * 0.62, f'{ratio:.2f}x', 11, MUTED)
    text(x, top + PANEL_H - 22, f'Geometric mean of {len(entry["stacks"]["pages"])} Lumen pages, closed loop; {entry["version"]}, {entry["date"]}.', 11, MUTED)


def series_panel(x, y, title, method, points, unit, fmt, note=None, missing='not measured', bounds=None, bands=(), hollow=(), ticks=4):
    """Points are (label, value, caption); bounds fix the axis, bands shade (low, high, caption) ranges, hollow marks points
    whose run could not tell a change from noise."""
    top = panel_frame(x, y, title, method)
    plot_x, plot_w, plot_h = x + 48, PANEL_W - 64, PANEL_H - 70
    measured = [value for _, value, _ in points if value is not None]
    low, high = bounds or (0, (max(measured) if measured else 1) * 1.25)
    step = plot_w / max(len(points) - 1, 1)

    def py(value):
        return top + plot_h - (min(max(value, low), high) - low) / (high - low) * plot_h

    for band_low, band_high, caption in bands:
        out.append(f'<rect x="{plot_x:.1f}" y="{py(band_high):.1f}" width="{plot_w:.1f}" height="{py(band_low) - py(band_high):.1f}" fill="{AIOROS}" fill-opacity="0.08"/>')
        text(plot_x + 4, py(band_low) - 4, caption, 9, MUTED)
    for tick in (low + (high - low) * k / ticks for k in range(ticks + 1)):
        line(plot_x, py(tick), plot_x + plot_w, py(tick))
        text(plot_x - 6, py(tick) + 4, fmt(tick), 10, MUTED, 'end')
    previous = None
    for i, (label, value, caption) in enumerate(points):
        px = plot_x + i * step
        text(px, top + plot_h + 16, label, 10, MUTED, 'middle')
        if value is None:
            text(px, top + plot_h - 6, missing, 9, MUTED, 'middle')
            previous = None
            continue
        if previous is not None:
            line(previous[0], previous[1], px, py(value), AIOROS, 2)
        fill = '#ffffff' if label in hollow else AIOROS
        out.append(f'<circle cx="{px:.1f}" cy="{py(value):.1f}" r="4" fill="{fill}" stroke="{AIOROS}" stroke-width="2"/>')
        text(px, py(value) - 9, fmt(value) + unit, 10, INK, 'middle')
        if caption:
            text(px + 6 if i == len(points) - 1 else px, py(value) + 18, caption, 9, MUTED, 'end' if i == len(points) - 1 else 'middle')
        previous = (px, py(value))
    if note:
        text(x, top + plot_h + 34, note, 11, MUTED)


def label(version):
    return version['version'].replace('0.1.0-', '')


def regression_points():
    points, index = [], None
    for version in crawled:
        measured = version.get('regression')
        if measured is None:
            index = None
        elif 'geomean' not in measured:
            index = 100.0
        elif index is not None:
            index *= 1 + measured['geomean']
        caption = measured.get('verdict') if measured else None
        points.append((label(version), index, caption))
    return points


def noisy():
    return {label(v) for v in crawled if v.get('regression', {}).get('verdict')}


crawled = [v for v in versions if 'offplan' in v or v.get('regression')]
crawl_date = max((v['offplan']['measured'] for v in crawled if 'offplan' in v), default='')
panels = [
    lambda x, y: stacks_panel(x, y),
    lambda x, y: series_panel(x, y, 'Lumen throughput, version to version', history['methods']['regression']['label'],
                              regression_points(), '', lambda v: f'{v:.0f}',
                              'Each version against the one before; req/s, higher is faster; first = 100.',
                              bounds=(80, 110), bands=[(95, 105, '±5%: noise on a loaded host'), (85, 115, 'within 15%: the bench passes')], hollow=noisy(), ticks=6),
    lambda x, y: series_panel(x, y, 'Posts the plan answers', f"{history['methods']['offplan']['label']}, server log, crawled {crawl_date}",
                              [(label(v), v.get('offplan', {}).get('planPercent'), None) for v in crawled], '%', lambda v: f'{v:.0f}',
                              'Versions before the off-plan log cannot say which posts the plan answered.', 'not logged', bounds=(0, 100)),
    lambda x, y: series_panel(x, y, 'Mean post, timed by the crawler', f"{history['methods']['offplan']['label']}, client side, crawled {crawl_date}",
                              [(label(v), v.get('offplan', {}).get('clientMeanMs'), None) for v in crawled], ' ms', lambda v: f'{v:.0f}',
                              'All seven samples, every post the crawler sent; lower is faster.', bounds=(0, 40)),
]
rows = math.ceil(len(panels) / 2)
height = TOP + rows * (PANEL_H + GAP) + 10
for i, draw in enumerate(panels):
    draw(24 + (i % 2) * (PANEL_W + 40), TOP + (i // 2) * (PANEL_H + GAP))
header = [
    f'<svg xmlns="http://www.w3.org/2000/svg" width="{WIDTH}" height="{height}" viewBox="0 0 {WIDTH} {height}" font-family="system-ui, -apple-system, Segoe UI, sans-serif">',
    f'<rect width="{WIDTH}" height="{height}" fill="#ffffff"/>',
    f'<text x="24" y="30" font-size="18" font-weight="bold" fill="{INK}">Aioros performance by version</text>',
    f'<text x="24" y="50" font-size="12" fill="{MUTED}">Each panel is one method with its own axis and runs; values from different methods are not comparable. Source: bench/history.json.</text>',
]
os.makedirs(os.path.dirname(os.path.abspath(target)), exist_ok=True)
with open(target, 'w') as svg:
    svg.write('\n'.join(header + out + ['</svg>']) + '\n')
