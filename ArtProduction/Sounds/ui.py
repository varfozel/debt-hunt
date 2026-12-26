"""The interface is a wooden box with papers in it: no beeps, everything is a small thing touched by a hand."""
from dsp import *
from wolf import thud, leaves
from foley import board, blow, seq, coin
from music import piano, gusli, hz


def dry(x, r, T, g=.05):
    return fade(wet(x, room(r, .22, .13), g)[:N(T)], .0006, .05)


def page(r, T, up=1.):
    """a sheet slides over another"""
    n = N(T)
    e = curve([(0, 0), (T*.25, .8), (T*.6, 1), (T, 0)], n)*np.clip(1+.35*wander(n, 38, r), .1, 2)
    x = k1(bp(white(n, r), 1300*up, 7200, 1)*e)+.5*k1(leaves(T, r, 900, 1500, 9000, e))+.35*k1(bp(white(n, r), 240,
        900, 1)*e)
    return k1(x)


def click():
    r = rng(3000)
    return dry(seq(.2, (blow(r, board(r, 640, 4200, 8, .06, -.35, .05), .0016, .12), .002, 1.),
        (blow(r, board(r, 210, 900, 5, .1), .004, .12), .002, .6)), r, .13)


def open_():
    r = rng(3010)
    return dry(seq(.8, (page(r, .30), .0, .55), (thud(r, 118, .09), .02, .38),
        (blow(r, board(r, 420, 3000, 9, .06), .002, .2), .26, .22)), r, .55)


def close():
    r = rng(3020)
    return dry(seq(.8, (page(r, .20, .8), .0, .42), (thud(r, 92, .10), .17, .8),
        (blow(r, board(r, 260, 2200, 9, .07), .004, .25), .172, .34)), r, .5)


def deny():
    r = rng(3030)
    b = board(r, 128, 1300, 10, .075, -.5, .14)
    return dry(seq(.6, (blow(r, b, .007, .3), .002, 1.), (blow(r, b, .008, .3), .125, .72)), r, .42)


def buy():
    r = rng(3040)
    return dry(seq(1.2, (thud(r, 88, .10), .01, .75), (blow(r, board(r, 190, 2400, 11, .06), .003, .3), .01, .6),
        (page(r, .22), .13, .30), (coin(r, 1., 1.2), .24, .16), (coin(r, 1., 1.), .30, .10),
        (coin(r, 1., .8), .335, .06)), r, .8)


def message():
    """soft, barely there: a finger on the wood and a breath of the motif"""
    r = rng(3050)
    n = N(1.3)
    e = curve([(0, 0), (.10, 1), (.45, .5), (1.3, 0)], n)
    t = np.arange(n)/SR
    x = sum(np.sin(2*np.pi*f*t*(1+.0004*k)+k)*g for k,
        (f, g) in enumerate(((hz(57), 1.), (hz(64), .5), (hz(69), .20))))
    y = .20*x*e+.10*svf(white(n, r), 880, 5, 'bp')*e
    put(y, blow(r, board(r, 330, 1500, 7, .07, -.5, .08), .005, .2), .002, .55)
    return dry(lp(y, 2200, 1), r, 1.25, .12)


def unlock():
    r = rng(3060)
    y = zeros(3.)
    L = board(r, 1100, 7600, 8, .015, -.1, .09)
    put(y, blow(r, L, .0006, .2), .004, .42)
    put(y, blow(r, L, .0007, .2), .11, .55)
    put(y, thud(r, 150, .06), .112, .30)
    for t, m, g in ((.20, 57, .42), (.42, 62, .42), (.66, 66, .5)):
        put(y, piano(m, r, .42, 2.3, .3), t, g)
        put(y, gusli(m+12, r, .4, 1.6, .3), t+.004, g*.16)
    return fade(wet(y, hall(r, 1.6, 1.4, -2), .30)[:N(2.6)], .0006, .9)


TABLE = {
    'ui_click': lambda: save('ui_click', click(), -28),
    'ui_open': lambda: save('ui_open', open_(), -26),
    'ui_close': lambda: save('ui_close', close(), -26),
    'ui_deny': lambda: save('ui_deny', deny(), -24.5),
    'ui_buy': lambda: save('ui_buy', buy(), -23),
    'ui_message': lambda: save('ui_message', message(), -30),
    'ui_unlock': lambda: save('ui_unlock', unlock(), -22)
}
