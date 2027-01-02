# Face and body recipes shared by the preview and the real build.
both=lambda n,v:{"l-"+n:v,"r-"+n:v}
REAL={"asym-jaw-1-l":.22,"asym-brown-1-r":.2,"asym-mouth-1-l":.18,"asym-nose-2-r":.2,"asym-eye-3-l":.15,"asym-cheek-1-r":.2,"mouth-lowerlip-middle-up":.25,"mouth-laugh-lines-in":.15}
FACE={
 "asian":dict(race=(.8,.2,0),skin="young_asian_male",brow="eyebrow012",h=.6,t={**REAL,
   **both("cheek-bones-incr",.25),**both("cheek-volume-decr",.1),**both("cheek-inner-decr",.05),"head-oval":.35,"head-fat-decr":.7,"head-scale-horiz-decr":.55,"measure-neck-height-decr":.3,
   "chin-bones-incr":.2,"chin-prominent-incr":.35,"chin-height-incr":.25,"chin-width-decr":.1,"chin-prognathism-decr":.25,
   "nose-width1-decr":.3,"nose-width2-decr":.35,"nose-width3-decr":.35,"nose-greek-incr":.3,"nose-scale-depth-incr":.2,"nose-point-width-decr":.2,"nose-flaring-decr":.4,"nose-scale-vert-decr":.2,
   **both("eye-height2-decr",.1),**both("eye-corner2-up",.3),**both("eye-bag-decr",.4),**both("eye-scale-incr",.1),
   "mouth-upperlip-volume-decr":.85,"mouth-lowerlip-volume-decr":.7,"mouth-upperlip-height-decr":.7,"mouth-lowerlip-height-decr":.45,"mouth-scale-horiz-incr":.25,"mouth-scale-depth-decr":.4,"mouth-trans-backward":.25,"mouth-angles-up":.35,"mouth-cupidsbow-incr":.3,
   "eyebrows-trans-down":.3,"eyebrows-angle-up":.1,**both("ear-wing-decr",.4),**both("ear-scale-decr",.2)}),
 "caucasian":dict(race=(0,1,0),skin="young_caucasian_male",brow="eyebrow001",h=.55,t={**REAL,
   **both("cheek-bones-incr",.3),**both("cheek-volume-decr",.18),"head-rectangular":.1,"head-oval":.3,"head-fat-decr":.7,"head-scale-horiz-decr":.3,"measure-neck-height-decr":.3,
   "chin-width-incr":.15,"chin-bones-incr":.35,"chin-prominent-incr":.35,"chin-cleft-incr":.15,"chin-height-incr":.15,
   "nose-width1-decr":.2,"nose-width2-decr":.2,"nose-width3-decr":.2,"nose-flaring-decr":.2,"nose-point-width-decr":.15,
   **both("eye-height2-decr",.1),**both("eye-corner2-up",.25),**both("eye-bag-decr",.4),"eyebrows-trans-down":.3,
   "mouth-lowerlip-volume-incr":.2,"mouth-angles-up":.5,"mouth-cupidsbow-incr":.3,"mouth-trans-backward":.1,**both("ear-wing-decr",.4),**both("ear-scale-decr",.2)}),
 "african":dict(race=(0,.2,.8),skin="young_african_male",brow="eyebrow008",h=.55,t={**REAL,
   **both("cheek-bones-incr",.3),**both("cheek-volume-decr",.18),"head-oval":.35,"head-fat-decr":.7,"head-scale-horiz-decr":.4,"measure-neck-height-decr":.3,
   "chin-bones-incr":.3,"chin-prominent-incr":.35,"chin-height-incr":.2,"chin-prognathism-decr":.2,
   "nose-width3-decr":.35,"nose-width2-decr":.2,"nose-flaring-decr":.3,"nose-greek-incr":.15,"nose-point-width-decr":.15,
   **both("eye-height2-decr",.1),**both("eye-bag-decr",.4),"eyebrows-trans-down":.2,
   "mouth-scale-vert-decr":.15,"mouth-scale-depth-decr":.2,"mouth-angles-up":.5,"mouth-cupidsbow-incr":.3,**both("ear-wing-decr",.4),**both("ear-scale-decr",.2)}),
}
 
BODY={
 "normal":(dict(muscle=.6,weight=.38,proportions=.85),{"torso-vshape-incr":.35,**both("upperarm-shoulder-muscle-incr",.15),"measure-waist-circ-decr":.1}),
 # wide where muscle sits (shoulders, back, chest, arms, thighs), narrow at the waist and joints
 "muscle":(dict(muscle=.9,weight=.36,proportions=1.0),{"torso-vshape-incr":.8,"torso-muscle-pectoral-incr":.5,"torso-muscle-dorsi-incr":.55,"measure-waist-circ-decr":.7,"hip-scale-horiz-decr":.4,"torso-scale-depth-incr":.12,"measure-shoulder-dist-decr":.35,
   **both("upperarm-muscle-incr",1.0),**both("upperarm-shoulder-muscle-incr",.6),**both("lowerarm-muscle-incr",.8),**both("upperarm-fat-decr",.4),**both("lowerarm-fat-decr",.4),"measure-wrist-circ-decr":.35,
   **both("upperleg-muscle-incr",.8),**both("lowerleg-muscle-incr",.8),"measure-knee-circ-decr":.35,"measure-ankle-circ-decr":.35,"measure-neck-circ-incr":.55,"stomach-tone-incr":1.0}),
}
