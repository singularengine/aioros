"""Summarizes off-plan crawls (run.sh) as Markdown tables, one row per crawl.

Server side, from each app's offplan.tsv (commits with AIOROS_OFFPLAN_LOG): requests, how many the engine answered and
why, and their times. Client side, from drive.json (every commit): the same requests timed by the crawler, which adds
the connection and the client's own work. Then each app's first GET and peak RSS.

With --json it prints instead one object per crawl with the figures bench/history.json keeps for a version.

usage: python3 -I summary.py [--json] <crawl-dir> [<crawl-dir> ...]
"""

import collections
import json
import os
import statistics
import sys

APPS = ['Gallery', 'Lumen', 'AdvancedToDoList', 'Showcase', 'ControlCatalog', 'Kartova', 'ReactiveRouting']


def p95(values):
    values = sorted(values)
    return values[min(len(values) - 1, int(0.95 * len(values)))] if values else 0


def server_rows(crawl):
    rows = []
    for app in APPS:
        path = os.path.join(crawl, app, 'offplan.tsv')
        if os.path.exists(path):
            rows += [(app, line.rstrip('\n').split('\t')) for line in open(path) if line.strip()]
    return rows


def client_rows(crawl):
    rows = []
    for app in APPS:
        path = os.path.join(crawl, app, 'drive.json')
        if os.path.exists(path):
            rows += [(app, request) for request in json.load(open(path)).get('requests', [])]
    return rows


def mean(values):
    return f'{statistics.mean(values):.1f}' if values else '-'


def main(crawls):
    print('## Posts, server side (offplan.tsv)\n')
    print('| crawl | posts | engine | plan % | median ms | p95 ms | mean ms | mean engine ms | 5xx |')
    print('|---|---|---|---|---|---|---|---|---|')
    for crawl in crawls:
        posts = [row for _, row in server_rows(crawl) if row[1] == 'POST']
        if not posts:
            print(f'| {os.path.basename(crawl)} | not logged | | | | | | | |')
            continue
        ms = [float(row[4]) for row in posts]
        engine = [float(row[4]) for row in posts if row[2] == 'engine']
        errors = sum(1 for row in posts if row[5].startswith('5'))
        print(f'| {os.path.basename(crawl)} | {len(posts)} | {len(engine)} | {100 * (len(posts) - len(engine)) / len(posts):.1f} | '
              f'{statistics.median(ms):.1f} | {p95(ms):.1f} | {mean(ms)} | {mean(engine)} | {errors} |')

    print('\n## Posts, client side (drive.json)\n')
    print('| crawl | posts | median ms | p95 ms | mean ms | 5xx |')
    print('|---|---|---|---|---|---|')
    for crawl in crawls:
        posts = [request for _, request in client_rows(crawl) if request['method'] == 'POST']
        ms = [request['ms'] for request in posts]
        errors = sum(1 for request in posts if str(request['status']).startswith('5'))
        print(f'| {os.path.basename(crawl)} | {len(posts)} | {statistics.median(ms) if ms else "-"} | {p95(ms)} | {mean(ms)} | {errors} |')

    print('\n## Why the engine answered a post\n')
    for crawl in crawls:
        reasons = collections.Counter((app, row[3]) for app, row in server_rows(crawl) if row[1] == 'POST' and row[2] == 'engine')
        print(f'- {os.path.basename(crawl)}: ' + (', '.join(f'{app} {reason} {count}' for (app, reason), count in sorted(reasons.items())) or 'none'))

    print('\n## Where the engine answered (route, method, reason and what left the plan, where the log names it)\n')
    for crawl in crawls:
        places = collections.Counter((app, row[0], row[1], row[3], row[6] if len(row) > 6 else '-') for app, row in server_rows(crawl) if row[2] == 'engine')
        print(f'- {os.path.basename(crawl)}: ' + ('; '.join(f'{app} {route} {method} {reason} {names} x{count}' for (app, route, method, reason, names), count in sorted(places.items())) or 'none'))

    print('\n## GETs the engine answered (server side)\n')
    for crawl in crawls:
        gets = [f'{app} {row[0]} {row[3]} {row[4]} ms' for app, row in server_rows(crawl) if row[1] == 'GET' and row[2] == 'engine']
        print(f'- {os.path.basename(crawl)}: ' + ('; '.join(gets) or 'none'))

    print('\n## First GET (client ms, server answer) and peak RSS (MB)\n')
    print('| app | ' + ' | '.join(os.path.basename(crawl) for crawl in crawls) + ' |')
    print('|---|' + '---|' * len(crawls))
    for app in APPS:
        cells = []
        for crawl in crawls:
            client = [request for name, request in client_rows(crawl) if name == app and request['method'] == 'GET']
            server = [row for name, row in server_rows(crawl) if name == app and row[1] == 'GET']
            memory = os.path.join(crawl, app, 'mem.txt')
            peak = '-'
            if os.path.exists(memory) and os.path.getsize(memory):
                peak = int(dict(line.split(':') for line in open(memory))['VmHWM'].split()[0]) // 1024
            first = f'{client[0]["ms"]} ms' if client else '-'
            answer = f'{server[0][2]} {server[0][3]} {server[0][4]} ms' if server else 'not logged'
            cells.append(f'{first} ({answer}), {peak} MB')
        print(f'| {app} | ' + ' | '.join(cells) + ' |')


def figures(crawl):
    posts = [row for _, row in server_rows(crawl) if row[1] == 'POST']
    client = [request for _, request in client_rows(crawl) if request['method'] == 'POST']
    ms = [float(row[4]) for row in posts]
    engine = [float(row[4]) for row in posts if row[2] == 'engine']
    client_ms = [request['ms'] for request in client]
    peaks = {}
    for app in APPS:
        memory = os.path.join(crawl, app, 'mem.txt')
        if os.path.exists(memory) and os.path.getsize(memory):
            peaks[app] = int(dict(line.split(':') for line in open(memory))['VmHWM'].split()[0]) // 1024
    heaviest = max(peaks, key=peaks.get) if peaks else None
    result = {
        'posts': len(client) or len(posts),
        'clientMeanMs': round(statistics.mean(client_ms), 1) if client_ms else None,
        'clientP95Ms': p95(client_ms) if client_ms else None,
        'errors': sum(1 for request in client if str(request['status']).startswith('5')),
        'peakRssMb': {'app': heaviest, 'mb': peaks[heaviest]} if heaviest else None,
    }
    if posts:
        result.update({
            'planPercent': round(100 * (len(posts) - len(engine)) / len(posts), 1),
            'meanMs': round(statistics.mean(ms), 1),
            'p95Ms': p95(ms),
            'meanEngineMs': round(statistics.mean(engine), 1) if engine else None,
            'engine': len(engine),
        })
    return result


if sys.argv[1:2] == ['--json']:
    print(json.dumps({os.path.basename(crawl): figures(crawl) for crawl in sys.argv[2:]}, indent=1))
else:
    main(sys.argv[1:])
