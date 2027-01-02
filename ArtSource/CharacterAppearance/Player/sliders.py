# Which MakeHuman shapes each game slider moves: (towards +1, towards -1). A name starting with "l-" moves both sides.
def P(n,a="incr",b="decr",w=1.0): return ({n+"-"+a:w},{n+"-"+b:w})
def UD(n,w=1.0): return P(n,"up","down",w)
def M(*ps):
    a,b={},{}
    for x,y in ps: a.update(x); b.update(y)
    return a,b
FACE={
 # the sliders the game already had, in their old order
 "HeadWidth":P("head-scale-horiz"),"HeadLength":P("head-scale-vert"),"Cheekbones":P("l-cheek-bones"),"CheekFullness":P("l-cheek-volume"),
 "JawWidth":({"head-square":.55,"chin-bones-incr":.4},{"head-invertedtriangular":.55,"chin-bones-decr":.4}),"JawHeight":P("chin-jaw-drop"),
 "ChinLength":P("chin-height"),"ChinWidth":P("chin-width"),"ChinForward":P("chin-prominent"),
 "BrowHeight":UD("eyebrows-trans"),"BrowTilt":UD("eyebrows-angle"),"BrowDepth":P("eyebrows-trans","forward","backward"),
 "EyeSize":P("l-eye-scale"),"EyeSpacing":P("l-eye-trans","out","in"),"EyeHeight":UD("l-eye-trans"),"EyeTilt":UD("l-eye-corner2"),"EyeOpen":P("l-eye-height2"),
 "NoseWidth":P("nose-scale-horiz"),"NoseLength":P("nose-scale-vert"),"NoseProjection":P("nose-scale-depth"),"BridgeHeight":P("nose-greek"),"BridgeWidth":P("nose-width1"),
 "NoseTip":UD("nose-point"),"NostrilSize":P("nose-flaring"),
 "MouthWidth":P("mouth-scale-horiz"),"MouthHeight":UD("mouth-trans"),"UpperLip":P("mouth-upperlip-height"),"LowerLip":P("mouth-lowerlip-height"),
 "MouthCorners":UD("mouth-angles"),"LipForward":P("mouth-scale-depth"),"EarSize":P("l-ear-scale"),"EarAngle":P("l-ear-wing"),
 # new with this model
 "EyeInnerCorner":UD("l-eye-corner1"),"EyeInnerHeight":P("l-eye-height1"),"EyeOuterHeight":P("l-eye-height3"),"EyeFold":P("l-eye-epicanthus","in","out"),
 "EyelidCrease":P("l-eye-eyefold","up","down"),"EyelidFullness":P("l-eye-eyefold","convex","concave"),"EyeDepth":P("l-eye-push1","out","in"),"EyeBags":P("l-eye-bag"),
 "ForeheadHeight":P("forehead-scale-vert"),"ForeheadSlope":P("forehead-nubian"),"Temples":P("forehead-temple"),"HeadDepth":P("head-scale-depth"),
 "FaceAge":P("head-age"),"FaceFat":P("head-fat"),"CheekInner":P("l-cheek-inner"),"CheekHeight":UD("l-cheek-trans"),
 "ChinBones":P("chin-bones"),"ChinCleft":P("chin-cleft"),"ChinJut":P("chin-prognathism"),
 "NoseHump":P("nose-hump"),"NoseCurve":P("nose-curve","convex","concave"),"NoseTipWidth":P("nose-point-width"),"NoseBase":UD("nose-base"),"NoseHeight":UD("nose-trans"),
 "NoseVolume":P("nose-volume"),"NostrilWidth":P("nose-nostrils-width"),"NoseMidWidth":P("nose-width2"),"NoseLowWidth":P("nose-width3"),
 "NoseDepth":P("nose-trans","forward","backward"),"NosePinch":P("nose-compression","compress","uncompress"),
 "UpperLipFullness":P("mouth-upperlip-volume"),"LowerLipFullness":P("mouth-lowerlip-volume"),"UpperLipWidth":P("mouth-upperlip-width"),"LowerLipWidth":P("mouth-lowerlip-width"),
 "UpperLipMiddle":UD("mouth-upperlip-middle"),"LowerLipMiddle":UD("mouth-lowerlip-middle"),"UpperLipEdge":UD("mouth-upperlip-ext"),"LowerLipEdge":UD("mouth-lowerlip-ext"),
 "CupidsBow":P("mouth-cupidsbow"),"CupidsBowWidth":P("mouth-cupidsbow-width"),"MouthTall":P("mouth-scale-vert"),"MouthDepth":P("mouth-trans","forward","backward"),
 "EarHeight":UD("l-ear-trans"),"EarLobe":P("l-ear-lobe"),
}
BODY={
 "ShoulderWidth":P("measure-shoulder-dist"),"NeckThickness":P("measure-neck-circ"),"ChestSize":P("measure-bust-circ"),"WaistSize":P("measure-waist-circ"),
 "ArmThickness":M(P("measure-upperarm-circ"),P("l-lowerarm-muscle",w=.5)),"LegThickness":M(P("measure-thigh-circ"),P("measure-calf-circ",w=.5)),
 "HipSize":P("measure-hips-circ"),"CalfSize":P("measure-calf-circ"),"ForearmSize":M(P("l-lowerarm-muscle"),P("l-lowerarm-fat",w=.5)),"HandSize":P("l-hand-scale"),
}
SHAPES=("oval","round","square","rectangular","triangular","invertedtriangular","diamond")
