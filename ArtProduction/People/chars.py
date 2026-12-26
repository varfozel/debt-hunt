# Who the five people are: body and face recipes for MakeHuman (MPFB) targets. Values are target weights.
# age: 0.5 = 25 years, 1.0 = 90 years.   L(...) sets a target on both sides.
def L(**k): return {p+n.replace('_','-'):v for n,v in k.items() for p in('l-','r-')}
C={}
C['d1']=dict(  # big heavy older man, rust orange canvas jacket, full grey beard, watch cap, rucksack
 name='Debtor_1',macro=dict(gender=1.0,age=.735,muscle=.58,weight=1.0,height=.60,proportions=.30,race=dict(caucasian=1,asian=0,african=0)),
 t={'head-square':.35,'head-fat-incr':.25,'head-age-incr':.25,'nose-volume-incr':.55,'nose-scale-horiz-incr':.35,'nose-hump-incr':.35,'nose-point-width-incr':.5,'nose-point-down':.25,
    'chin-width-incr':.35,'chin-prominent-incr':.15,'mouth-angles-down':.35,'mouth-upperlip-volume-decr':.4,'mouth-lowerlip-volume-decr':.15,'mouth-scale-horiz-incr':.15,'mouth-laugh-lines-in':.35,
    'eyebrows-trans-forward':.45,'eyebrows-trans-down':.35,'eyebrows-angle-down':.2,'forehead-trans-backward':.15,'neck-double-incr':.35,'neck-scale-horiz-incr':.35,
    'asym-nose-1-l':.35,'asym-brown-1-r':.4,'asym-mouth-1-l':.3,'asym-eye-1-r':.25,'asym-jaw-1-l':.25,'stomach-tone-decr':.6,'stomach-pregnant-incr':.35,'measure-waist-circ-incr':.55,'measure-bust-circ-incr':.35,'measure-shoulder-dist-incr':.35,'upperlegs-height-decr':.55,'lowerlegs-height-decr':.45,
    **L(eye_bag_incr=.55,eye_bag_out=.35,eye_eyefold_down=.45,eye_height2_decr=.3,eye_height3_decr=.2,eye_scale_decr=.18,eye_push2_in=.25,cheek_volume_incr=.2,cheek_trans_down=.3,ear_scale_incr=.35,ear_lobe_incr=.4,hand_scale_incr=.25,hand_fingers_diameter_incr=.4,foot_scale_incr=.12)})
C['d2']=dict(  # tall lean young man, moss green parka with the hood up, rubber boots
 name='Debtor_2',macro=dict(gender=1.0,age=.525,muscle=.47,weight=.34,height=.70,proportions=.55,race=dict(caucasian=.8,asian=.2,african=0)),
 t={'head-oval':.3,'head-scale-horiz-decr':.25,'head-fat-decr':.45,'nose-scale-vert-incr':.35,'nose-hump-incr':.25,'nose-scale-depth-incr':.35,'nose-point-width-decr':.2,'nose-width2-incr':.2,
    'chin-height-incr':.2,'chin-prominent-incr':.2,'chin-jaw-drop-decr':.1,'mouth-scale-horiz-decr':.05,'mouth-lowerlip-volume-incr':.1,'mouth-angles-down':.2,'eyebrows-trans-forward':.15,'eyebrows-angle-up':.15,
    'forehead-scale-vert-incr':.15,'neck-scale-vert-incr':.3,'neck-scale-horiz-decr':.15,'measure-shoulder-dist-decr':.05,
    'upperlegs-height-decr':.15,'lowerlegs-height-decr':.2,'asym-nose-2-r':.35,'asym-brown-2-l':.35,'asym-mouth-2-r':.25,'asym-eye-3-l':.25,'asym-jaw-2-r':.3,'asym-ear-1-l':.4,
    **L(cheek_bones_incr=.35,cheek_volume_decr=.55,cheek_inner_decr=.3,eye_bag_incr=.35,eye_eyefold_down=.15,eye_height2_decr=.15,ear_wing_incr=.45,hand_fingers_length_incr=.2)})
C['d3']=dict(  # short sturdy woman near fifty, mustard oilskin, brimmed hat, satchel
 name='Debtor_3',macro=dict(gender=0.0,age=.675,muscle=.52,weight=.82,height=.50,proportions=.40,cupsize=.55,firmness=.35,race=dict(caucasian=1,asian=0,african=0)),
 t={'head-round':.35,'head-fat-incr':.3,'head-age-incr':.2,'nose-scale-horiz-incr':.2,'nose-volume-incr':.3,'nose-point-up':.15,'nose-width3-incr':.2,'chin-width-incr':.2,'chin-height-decr':.15,
    'mouth-upperlip-volume-decr':.35,'mouth-angles-down':.25,'mouth-laugh-lines-in':.35,'mouth-scale-horiz-incr':.1,'eyebrows-trans-down':.1,'neck-double-incr':.3,'neck-scale-vert-decr':.2,
    'asym-nose-3-l':.3,'asym-brown-1-l':.35,'asym-mouth-1-r':.3,'asym-eye-2-r':.3,'asym-jaw-1-r':.2,'asym-cheek-1-l':.3,'measure-waist-circ-incr':.45,'stomach-tone-decr':.5,'measure-shoulder-dist-incr':.2,'upperlegs-height-decr':.5,'lowerlegs-height-decr':.45,
    **L(eye_bag_incr=.45,eye_eyefold_down=.35,eye_height3_decr=.2,eye_corner2_down=.2,cheek_volume_incr=.3,cheek_bones_incr=.25,cheek_trans_down=.2,upperarm_fat_incr=.2)})
C['d4']=dict(  # young woman, faded blue denim jacket over a hoodie, beanie, scarf, braid
 name='Debtor_4',macro=dict(gender=0.0,age=.52,muscle=.52,weight=.42,height=.62,proportions=.55,cupsize=.42,firmness=.6,race=dict(caucasian=.55,asian=.15,african=.30)),
 t={'head-diamond':.25,'head-fat-decr':.2,'nose-scale-horiz-decr':.05,'nose-width1-incr':.2,'nose-hump-incr':.12,'nose-scale-vert-incr':.1,'chin-triangle':.15,'chin-prominent-incr':.15,'mouth-lowerlip-volume-incr':.15,'mouth-angles-down':.15,
    'eyebrows-trans-down':.15,'eyebrows-angle-down':.1,'neck-scale-horiz-decr':.05,
    'upperlegs-height-decr':.15,'lowerlegs-height-decr':.2,'asym-nose-4-r':.3,'asym-brown-2-r':.4,'asym-mouth-2-l':.3,'asym-eye-4-l':.25,'asym-jaw-3-l':.25,'asym-ear-2-r':.3,
    **L(cheek_bones_incr=.45,cheek_volume_decr=.25,eye_bag_incr=.22,eye_height2_decr=.12,eye_eyefold_down=.1)})
C['col']=dict(  # the collector: very tall, thin, sixty, long dark coat, flat cap
 name='Collector',macro=dict(gender=1.0,age=.80,muscle=.42,weight=.24,height=.86,proportions=.30,race=dict(caucasian=1,asian=0,african=0)),
 t={'head-rectangular':.35,'head-scale-vert-incr':.35,'head-scale-horiz-decr':.35,'head-fat-decr':.75,'nose-hump-incr':.65,'nose-scale-depth-incr':.45,'nose-scale-vert-incr':.35,'nose-point-down':.45,'nose-point-width-decr':.3,'nose-width3-decr':.15,
    'chin-height-incr':.35,'chin-prominent-incr':.35,'chin-bones-incr':.3,'chin-width-decr':.1,'mouth-upperlip-volume-decr':.75,'mouth-lowerlip-volume-decr':.6,'mouth-scale-horiz-incr':.3,'mouth-angles-down':.45,'mouth-laugh-lines-in':.55,
    'eyebrows-trans-forward':.6,'eyebrows-trans-down':.45,'forehead-temple-decr':.55,'neck-scale-horiz-decr':.3,'neck-scale-vert-incr':.35,
    'upperlegs-height-decr':.2,'lowerlegs-height-decr':.25,'asym-nose-1-r':.3,'asym-brown-1-l':.3,'asym-mouth-1-r':.45,'asym-eye-5-l':.3,'asym-jaw-2-l':.25,
    **L(cheek_bones_incr=.75,cheek_volume_decr=.9,cheek_inner_decr=.6,eye_bag_incr=.6,eye_bag_out=.3,eye_eyefold_down=.6,eye_height2_decr=.35,eye_height3_decr=.2,eye_push2_in=.55,ear_scale_vert_incr=.35,ear_lobe_incr=.5,hand_fingers_length_incr=.45,hand_fingers_diameter_decr=.2)})
HEIGHT=dict(d1=1.88,d2=1.84,d3=1.62,d4=1.71,col=1.94)   # barefoot, metres: the body is scaled to this after the targets

LIFT=dict(d1=.028,d2=.026,d3=.026,d4=.028,col=.020)      # thickness of the sole under the bare foot, metres
SHAFT=dict(d1=.205,d2=.355,d3=.250,d4=.165,col=.130)     # height of the boot shaft above the ground

C['ref']=dict(name='ref',macro=dict(gender=.5,age=.5,muscle=.5,weight=.5,height=.5,proportions=.5,race=dict(caucasian=1,asian=0,african=0)),t={})   # neutral body: shared coordinates for painting skin
HEIGHT['ref']=1.70
