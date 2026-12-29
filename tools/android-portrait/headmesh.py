"""Erzeugt den Kopf aus dem CC0-Grundnetz von MakeHuman."""
import numpy as np
from pathlib import Path
DATA = Path('mh/makehuman/data')
T = DATA/'targets'

def load():
    verts, faces, group = [], {}, None
    for line in open(DATA/'3dobjs/base.obj'):
        if line.startswith('v '): verts.append([float(p) for p in line.split()[1:4]])
        elif line.startswith('g '): group = line.split()[1]; faces.setdefault(group, [])
        elif line.startswith('f '): faces[group].append([int(p.split('/')[0])-1 for p in line.split()[1:]])
    return np.array(verts), faces

def apply(verts, name, weight):
    for line in open(T/(name+'.target')):
        if line[0] == '#' or not line.strip(): continue
        p = line.split(); verts[int(p[0])] += weight*np.array([float(p[1]), float(p[2]), float(p[3])])

SHAPE = {
 'macrodetails/caucasian-female-young': .5, 'macrodetails/asian-female-young': .35, 'macrodetails/african-female-young': .15,
 'macrodetails/universal-female-young-averagemuscle-averageweight': .6,
 'macrodetails/universal-female-young-averagemuscle-minweight': .4,
 'macrodetails/proportions/female-young-averagemuscle-averageweight-idealproportions': .8,
}
FACE = {'head/head-oval': .5, 'head/head-invertedtriangular': .25, 'chin/chin-triangle': .3, 'chin/chin-width-decr': .25,
 'nose/nose-scale-horiz-decr': .35, 'nose/nose-point-width-decr': .4, 'nose/nose-point-up': .2, 'nose/nose-volume-decr': .2,
 'mouth/mouth-upperlip-volume-incr': .12, 'mouth/mouth-lowerlip-volume-incr': .15, 'mouth/mouth-cupidsbow-incr': .3,
 'mouth/mouth-angles-up': .25, 'neck/neck-scale-horiz-decr': .35, 'neck/neck-scale-depth-decr': .25, 'neck/neck-scale-vert-incr': .4}
BOTH = {'eyes/%s-eye-scale-incr': .35, 'eyes/%s-eye-corner2-up': .35, 'cheek/%s-cheek-bones-incr': .45,
 'cheek/%s-cheek-volume-decr': .2, 'eyes/%s-eye-bag-decr': .5}

def build(extra=None, eyeclose=0.0):
    verts, faces = load()
    for table in (SHAPE, FACE):
        for name, w in table.items(): apply(verts, name, w)
    for name, w in BOTH.items():
        for side in 'lr': apply(verts, name % side, w)
    for name, w in (extra or {}).items(): apply(verts, name, w)
    if eyeclose:
        for side in ('left', 'right'): apply(verts, f'expression/units/caucasian/eye-{side}-closure', eyeclose)
    return verts, faces

if __name__ == '__main__':
    v, f = build()
    for g in ('body','helper-l-eye','helper-r-eye','helper-hair','joint-neck','joint-head','joint-head-2','joint-mouth','helper-l-eyelashes-1','helper-l-eyelashes-2','joint-l-eye'):
        ids = sorted({i for q in f[g] for i in q}); a = v[ids]; print(g, len(ids), a.min(0).round(3), a.max(0).round(3))
