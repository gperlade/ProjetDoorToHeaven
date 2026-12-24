"""
Construit un personnage de Project Door to Heaven dans Blender et l'exporte en FBX pour Unity.

Lancement (Blender sans fenêtre), depuis la racine du projet :
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --factory-startup
      --python Tools/Blender/build_character.py -- --character jaffa_warrior
      --output Assets/Art/Characters/JaffaWarrior/JaffaWarrior.fbx [--preview <dossier des images>] [--blend <fichier .blend>]

Personnages disponibles : voir CHARACTERS en bas du fichier.
"""

import math
import os
import sys

import bpy

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import dth_character as dth  # noqa: E402


# ----------------------------------------------------------------------------------------------
# Corps commun (homme de 1,80 m, pose en T)
# ----------------------------------------------------------------------------------------------

def human_body(skin, build=1.0):
    """Corps lisse : nœuds (position, rayon x, rayon y) et arêtes. build > 1 : plus massif."""
    b = build
    nodes = [
        ((0, 0, 0.95), 0.150 * b, 0.100 * b),   # 0 bassin (racine)
        ((0, 0, 1.08), 0.135 * b, 0.095 * b),   # 1 taille
        ((0, 0, 1.27), 0.165 * b, 0.110 * b),   # 2 poitrine
        ((0, 0, 1.40), 0.170 * b, 0.100 * b),   # 3 haut du torse
        ((0, 0, 1.49), 0.060, 0.060),           # 4 base du cou
        ((0, 0, 1.58), 0.055, 0.055),           # 5 haut du cou
    ]
    edges = [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5)]
    for sign in (1, -1):
        s = len(nodes)
        nodes += [
            ((0.19 * sign, 0, 1.43), 0.060 * b, 0.060 * b),   # épaule
            ((0.46 * sign, 0, 1.43), 0.045 * b, 0.045 * b),   # coude
            ((0.70 * sign, 0, 1.43), 0.035, 0.035),           # poignet
            ((0.77 * sign, 0, 1.43), 0.024, 0.045),           # paume
            ((0.84 * sign, 0, 1.43), 0.018, 0.035),           # doigts
        ]
        edges += [(3, s), (s, s + 1), (s + 1, s + 2), (s + 2, s + 3), (s + 3, s + 4)]
        h = len(nodes)
        nodes += [
            ((0.095 * sign, 0, 0.90), 0.085 * b, 0.085 * b),   # hanche
            ((0.100 * sign, 0, 0.50), 0.058 * b, 0.058 * b),   # genou
            ((0.100 * sign, 0.01, 0.09), 0.045, 0.045),        # cheville
            ((0.100 * sign, -0.15, 0.024), 0.040, 0.035),       # pointe du pied
            ((0.100 * sign, 0.05, 0.024), 0.038, 0.035),        # talon
        ]
        edges += [(0, h), (h, h + 1), (h + 1, h + 2), (h + 2, h + 3), (h + 2, h + 4)]
    return dth.body(nodes, edges, skin)


def human_head(skin, eye, z=0.0):
    """Tête chauve, traits simples. z : décalage vertical."""
    dth.ellipsoid((0, -0.005, 1.665 + z), (0.088, 0.105, 0.118), skin, "Head", segments=24, rings=16)
    dth.ellipsoid((0, -0.035, 1.600 + z), (0.064, 0.068, 0.058), skin, "Head")                 # mâchoire
    dth.ellipsoid((0, -0.102, 1.660 + z), (0.013, 0.018, 0.024), skin, "Head", segments=12, rings=8)  # nez
    dth.ellipsoid((0, -0.080, 1.699 + z), (0.066, 0.020, 0.011), skin, "Head")                 # arcades
    for sign in (1, -1):
        dth.ellipsoid((0.089 * sign, 0.0, 1.660 + z), (0.013, 0.026, 0.036), skin, "Head", segments=12, rings=8)  # oreille
        dth.ellipsoid((0.034 * sign, -0.094, 1.680 + z), (0.012, 0.008, 0.009), eye, "Head", segments=10, rings=6)  # œil


# ----------------------------------------------------------------------------------------------
# Guerrier jaffa
# ----------------------------------------------------------------------------------------------

def jaffa_armor(armor, chainmail, leather, gold, trim):
    """Armure de guerrier jaffa : plastron, lames du ventre, épaulières, jupe de plaques, brassards, jambières."""
    # Plastron et dos
    dth.arc_slab("ChestPlate", (0, 0, 0), (0.188, 0.128), (0.182, 0.118), 1.23, 1.45, -165, -15, 0.016, armor, "Spine2", segments=16)
    dth.arc_slab("BackPlate", (0, 0, 0), (0.188, 0.122), (0.182, 0.112), 1.23, 1.45, 15, 165, 0.016, armor, "Spine2", segments=16)
    # Bandes dorées en haut du plastron
    dth.arc_slab("ChestTrim", (0, 0, 0), (0.192, 0.131), (0.190, 0.126), 1.41, 1.45, -160, -20, 0.012, trim, "Spine2", segments=16)
    # Lames du ventre (chacune un peu plus large que celle du dessus)
    for i, (z0, z1) in enumerate(((1.15, 1.235), (1.075, 1.16), (1.00, 1.085))):
        grow = 0.006 * i
        bone = "Spine1" if i == 0 else "Spine"
        dth.arc_slab(f"Lame{i}", (0, 0, 0), (0.168 + grow, 0.123 + grow), (0.172 + grow, 0.126 + grow), z0, z1, -170, -10,
                     0.014, armor, bone, segments=16)
    # Gorgerin
    dth.arc_slab("Gorget", (0, 0, 0), (0.120, 0.105), (0.085, 0.078), 1.44, 1.495, 0, 360, 0.012, armor, "Spine2", segments=20)
    # Ceinture et boucle
    dth.arc_slab("Belt", (0, 0, 0), (0.166, 0.120), (0.166, 0.120), 0.925, 1.005, 0, 360, 0.018, leather, "Hips", segments=24)
    dth.box((0, -0.140, 0.965), (0.070, 0.016, 0.058), gold, "Hips", bevel=0.005)

    for sign in (1, -1):
        up_leg = dth.side_bone(sign, "UpLeg")
        # Épaulières : trois plaques superposées autour du haut du bras
        for i, (x0, x1, r) in enumerate(((0.12, 0.245, 0.100), (0.175, 0.29, 0.090), (0.23, 0.33, 0.080))):
            xa, xb = (x0, x1) if sign > 0 else (-x1, -x0)
            dth.arc_slab(f"Pauldron{i}", (0, 0, 1.43), (r, r * 0.92), (r, r * 0.92), xa, xb, 95, 265, 0.014, armor,
                         dth.side_bone(sign, "Arm"), segments=14, axis="X")
        dth.arc_slab("PauldronTrim", (0, 0, 1.43), (0.083, 0.076), (0.083, 0.076), *(sorted((0.30 * sign, 0.33 * sign))),
                     100, 260, 0.010, trim, dth.side_bone(sign, "Arm"), segments=14, axis="X")
        # Brassards
        dth.tube((0.50 * sign, 0, 1.43), (0.685 * sign, 0, 1.43), 0.050, 0.043, armor, dth.side_bone(sign, "ForeArm"), vertices=14)
        dth.tube((0.50 * sign, 0, 1.43), (0.515 * sign, 0, 1.43), 0.054, 0.054, trim, dth.side_bone(sign, "ForeArm"), vertices=14)
        # Jupe : trois panneaux par côté (devant, côté, derrière), en lames qui s'évasent vers le bas
        for name, a0, a1 in (("Front", -88, -40), ("Side", -35, 35), ("Back", 40, 88)):
            if sign < 0:
                a0, a1 = 180 - a1, 180 - a0
            for i in range(4):
                z_top = 0.94 - i * 0.095
                z_bottom = z_top - 0.11
                grow = 0.012 * i
                # Chaque lame suit le bassin et la cuisse, de plus en plus la cuisse vers le bas (25 % à 55 %) :
                # la jupe accompagne la jambe sans se soulever comme un volet. Les lames de côté suivent moins la cuisse.
                share = (0.25 + 0.10 * i) * (0.6 if name == "Side" else 1.0)
                dth.arc_slab(f"Skirt{name}{i}", (0, 0, 0), (0.185 + grow + 0.012, 0.135 + grow + 0.012), (0.172 + grow, 0.125 + grow),
                             z_bottom, z_top, a0, a1, 0.010, armor if i % 2 == 0 else chainmail, dth.blend("Hips", up_leg, share), segments=6)
        # Jambières et genouillères
        leg = dth.side_bone(sign, "Leg")
        dth.tube((0.10 * sign, -0.005, 0.15), (0.10 * sign, -0.005, 0.44), 0.058, 0.064, armor, leg, vertices=16)
        dth.ellipsoid((0.10 * sign, -0.055, 0.50), (0.052, 0.032, 0.055), armor, leg)
        # Revers de botte
        dth.tube((0.10 * sign, 0.005, 0.135), (0.10 * sign, 0.005, 0.165), 0.060, 0.060, leather, leg, vertices=16)


def jaffa_warrior():
    # Couleurs telles qu'on les voit à l'écran (sRGB).
    skin = dth.material("Skin", (0.42, 0.29, 0.21), 0.0, 0.65)
    eye = dth.material("Eye", (0.08, 0.06, 0.05), 0.0, 0.4)
    chainmail = dth.material("Chainmail", (0.44, 0.44, 0.45), 0.8, 0.55)
    armor = dth.material("Armor", (0.30, 0.30, 0.32), 0.85, 0.45)
    leather = dth.material("Leather", (0.30, 0.19, 0.12), 0.0, 0.7)
    cloth = dth.material("Cloth", (0.20, 0.18, 0.16), 0.0, 0.85)
    gold = dth.material("Gold", (0.86, 0.66, 0.26), 1.0, 0.3)
    trim = dth.material("Trim", (0.72, 0.56, 0.26), 1.0, 0.4)

    body_mesh = human_body(skin)
    dth.paint_regions(body_mesh, [
        (leather, lambda c: c.z < 0.16 or abs(c.x) > 0.69),          # bottes et gants
        (cloth, lambda c: c.z < 0.93),                               # pantalon
        (chainmail, lambda c: c.z < 1.48 and abs(c.x) < 0.47),       # cotte de mailles (torse et haut des bras)
        (skin, lambda c: True),                                      # avant-bras, cou
    ])
    human_head(skin, eye)
    # Marque dorée du front, signe des Jaffas
    dth.ellipsoid((0, -0.103, 1.733), (0.020, 0.008, 0.026), gold, "Head", segments=12, rings=8)
    dth.box((0, -0.109, 1.733), (0.006, 0.006, 0.040), gold, "Head", bevel=0.002)
    jaffa_armor(armor, chainmail, leather, gold, trim)


CHARACTERS = {
    "jaffa_warrior": ("JaffaWarrior", jaffa_warrior),
}


# ----------------------------------------------------------------------------------------------
# Lancement
# ----------------------------------------------------------------------------------------------

def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    args = {"character": None, "output": None, "preview": None, "blend": None}
    i = 0
    while i < len(argv):
        key = argv[i].lstrip("-")
        if key in args and i + 1 < len(argv):
            args[key] = argv[i + 1]
            i += 2
        else:
            raise SystemExit(f"Argument inconnu : {argv[i]}")
    if args["character"] not in CHARACTERS:
        raise SystemExit(f"--character attendu parmi : {', '.join(CHARACTERS)}")
    return args


def main():
    args = parse_args()
    name, build = CHARACTERS[args["character"]]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    armature = dth.create_armature()
    build()
    character = dth.assemble(name, armature)
    dth.report(character)
    if args["blend"]:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args["blend"]))
    if args["output"]:
        output = os.path.abspath(args["output"])
        os.makedirs(os.path.dirname(output), exist_ok=True)
        dth.export_fbx(output)
    if args["preview"]:
        os.makedirs(args["preview"], exist_ok=True)
        prefix = os.path.join(args["preview"], name)
        dth.render_views(prefix, [("face", 25, 1.35, 4.2, 0.95), ("dos", 200, 1.35, 4.2, 0.95), ("tete", 20, 1.68, 1.1, 1.62)])
        dth.pose_test(armature)
        dth.render_views(prefix, [("pose", 15, 1.35, 4.2, 0.95)])
        dth.rest_pose(armature)


main()
