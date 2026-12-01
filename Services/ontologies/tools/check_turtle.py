"""A check of the Turtle the ontology generators of MPAI write (no library is installed here): every token is a term, a prefixed name has a declared prefix,
and the statements follow subject (predicate object (, object)* (; predicate ...)*) . - the subset of Turtle the generators use. Prints the number of triples.

    python -I check_turtle.py aif.ttl
"""
import re, sys

text = open(sys.argv[1], encoding='utf-8').read()
prefixes = dict(re.findall(r'@prefix (\w+): <([^>]+)> \.', text))
body = re.sub(r'@prefix [^\n]*\n', '', text)
token = re.compile(r'\s*(<[^>\s]*>|"(?:[^"\\]|\\.)*"(?:@\w+|\^\^\w+:\w+)?|[A-Za-z][\w-]*:[\w\-]*|a\b|;|,|\.)')
toks, pos = [], 0
while body[pos:].strip():
    m = token.match(body, pos)
    if not m: sys.exit('bad token at ' + repr(body[pos:pos + 80]))
    toks.append(m.group(1)); pos = m.end()

def term(x):
    if x in (';', ',', '.'): sys.exit('a term expected, found ' + x)
    if x.startswith(('<', '"')) or x == 'a': return
    if x.split(':')[0] not in prefixes: sys.exit('undeclared prefix in ' + x)

i = triples = 0
while i < len(toks):
    term(toks[i]); i += 1
    while True:
        term(toks[i]); i += 1
        while True:
            term(toks[i]); i += 1; triples += 1
            if toks[i] == ',': i += 1; continue
            break
        if toks[i] == ';': i += 1; continue
        if toks[i] == '.': i += 1; break
        sys.exit('";" or "." expected, found ' + toks[i])
print(f'{sys.argv[1]}: Turtle well formed, {triples} triples')
