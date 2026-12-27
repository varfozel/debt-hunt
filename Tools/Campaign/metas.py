"""Writes the missing .meta files under Assets, with import settings that suit the file. A .meta that exists is never touched.
  python metas.py                        lists what is missing in the project, writes nothing
  python metas.py --do                   writes them; refuses while the editor has the project open, --open overrides that
  python metas.py --overlay NAME [...]   <work>/overlay/NAME/Assets, files that are not in the project yet; what the project already has a .meta for is left out, that one wins in the merge
  python metas.py --root DIR             any folder that holds Assets
  Each of them only lists without --do. --quiet prints totals only.
GUIDs are random. Run it once per new file and keep the .meta with the file from then on."""
import argparse, os, re, struct, sys, uuid
from paths import PROJECT, WORK as _W
WORK = _W + "/overlay/"
END = "  userData: \n  assetBundleName: \n  assetBundleVariant: \n"

def plain(kind, extra=""): return "%s:\n  externalObjects: {}\n%s%s" % (kind, extra, END)

# --- textures ---------------------------------------------------------------------------------
NORMAL = set("n nrm nor norm normal normals bump".split())
DATA = set("""m r h s ao mr orm arm mra mrao mask masks metallic metalness smoothness gloss glossiness roughness rough occlusion height displacement disp
    data flow noise grain breakup puff wind id ids thickness curvature lut depth cavity dirt scratches coverage weights splat control""".split())
SKIP = set("gl dx ogl directx opengl lod v".split())
FLAT = re.compile(r"/(ui|hud|menu|icons?|cursors?)/|/(ui|icon|cursor)_", re.I)

def words(name): return [w.lower() for w in re.findall(r"[A-Z]+(?![a-z])|[A-Z]?[a-z]+|\d+", name)]

def role(path):
    """color, normal or data, told by the last word of the name that says something."""
    for w in reversed(words(os.path.splitext(os.path.basename(path))[0])):
        if w.isdigit() or w in SKIP or w == "k": continue
        if w in NORMAL: return "normal"
        if w in DATA: return "data"
        return "color"
    return "color"

def picture(path):
    """width, height, has an alpha channel that is used"""
    b = open(path, "rb").read(65536 if not path.lower().endswith((".jpg", ".jpeg")) else 4 << 20); low = path.lower()
    if b[:8] == b"\x89PNG\r\n\x1a\n":
        w, h = struct.unpack(">II", b[16:24]); alpha = b[25] in (4, 6) or b"tRNS" in b[:4096]
        if alpha:
            try:
                from PIL import Image
                a = Image.open(path).convert("RGBA").getchannel("A"); alpha = a.getextrema()[0] < 255
            except ImportError: pass
        return w, h, alpha
    if b[:2] == b"\xff\xd8":
        i = 2
        while i < len(b) - 9:
            if b[i] != 255: i += 1; continue
            if b[i + 1] in range(0xC0, 0xD0) and b[i + 1] not in (0xC4, 0xC8, 0xCC): h, w = struct.unpack(">HH", b[i + 5:i + 9]); return w, h, False
            i += 2 + (struct.unpack(">H", b[i + 2:i + 4])[0] if b[i + 1] not in (0xFF, 0x01) and not 0xD0 <= b[i + 1] <= 0xD9 else 0) if b[i + 1] != 0xFF else 1
    if low.endswith(".exr"):
        m = b.find(b"dataWindow\0box2i\0")
        if m >= 0: x0, y0, x1, y1 = struct.unpack("<4i", b[m + 21:m + 37]); return x1 - x0 + 1, y1 - y0 + 1, False
    if low.endswith(".hdr"):
        m = re.search(rb"-Y (\d+) \+X (\d+)", b)
        if m: return int(m.group(2)), int(m.group(1)), False
    if low.endswith(".tga"): return struct.unpack("<HH", b[12:16]) + (b[16] == 32,)
    return 2048, 2048, False

def texture(path, kind=None, size=None, alpha=None, clamp=None, mips=True, flat=None, best=True):
    if size is None:
        w, h, found = picture(path); size = max(w, h); alpha = found if alpha is None else alpha
    name = words(os.path.basename(path)); kind = kind or role(path); lut = "lut" in name
    flat = bool(FLAT.search("/" + path)) and kind == "color" if flat is None else flat
    if lut or flat: mips = False
    clamp = (lut or flat or "puff" in name) if clamp is None else clamp
    top = 32
    while top < min(size, 8192): top *= 2
    press = 0 if lut or flat and size <= 512 else 2 if best else 1
    square = size and (size & (size - 1)) == 0
    plat = "".join("""  - serializedVersion: 4
    buildTarget: %s
    maxTextureSize: %d
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: %d
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
""" % (t, top, press) for t in ("DefaultTexturePlatform", "Standalone"))
    wrap = int(clamp)
    return """TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: %d
    sRGBTexture: %d
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: %d
    alphaTestReferenceValue: 0.46
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: %d
    aniso: %d
    mipBias: 0
    wrapU: %d
    wrapV: %d
    wrapW: %d
  nPOTScale: %d
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 100
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: %d
  alphaIsTransparency: %d
  spriteTessellationDetail: -1
  textureType: %d
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
%s  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
%s""" % (mips, kind == "color" and not lut and not path.lower().endswith((".exr", ".hdr")), "cutout" in name, 1 if clamp else 2, 1 if clamp else 4, wrap, wrap, wrap,
         0 if flat or not square else 1, 1 if alpha else 0, bool(alpha and kind == "color"), 1 if kind == "normal" else 2 if flat else 0, plat, END)

# --- sound --------------------------------------------------------------------------------------
def seconds(path):
    b = open(path, "rb").read(1 << 16)
    if b[:4] != b"RIFF": return max(os.path.getsize(path) / 24000, .1)
    i, rate = 12, 176400
    while i < len(b) - 8:
        k, n = b[i:i + 4], struct.unpack("<I", b[i + 4:i + 8])[0]
        if k == b"fmt ": rate = struct.unpack("<I", b[i + 16:i + 20])[0]
        if k == b"data": return min(n, os.path.getsize(path)) / max(rate, 1)
        i += 8 + n + (n & 1)
    return os.path.getsize(path) / rate

def sound(path):
    # Short ones lie ready in memory, long ones are read while they play.
    t = seconds(path); load = 0 if t < 6 else 1 if t < 40 else 2
    return """AudioImporter:
  externalObjects: {}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: %d
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: %s
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {}
  forceToMono: 0
  normalize: 0
  loadInBackground: %d
  ambisonic: 0
  3D: 1
%s""" % (load, ("0.9", "0.8", "0.7")[load], int(load > 0), END)

# --- models -------------------------------------------------------------------------------------
def model(path):
    b = open(path, "rb").read()
    skin, moves = b"Deformer" in b and b"Cluster" in b, b"AnimationCurve" in b
    return """ModelImporter:
  serializedVersion: 22200
  internalIDToNameTable: []
  externalObjects: {}
  materials:
    materialImportMode: 0
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName: 
    animationImportErrors: 
    animationImportWarnings: 
    animationRetargetingWarnings: 
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 1
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations: []
    isReadable: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importPhysicalCameras: 1
    importVisibility: 1
    importBlendShapes: 1
    importCameras: 0
    importLights: 0
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 1
    preserveHierarchy: 0
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: %d
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: %d
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    legTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName: 
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {instanceID: 0}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: %d
  humanoidOversampling: 1
  avatarSetup: %d
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 1
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
%s""" % (0 if skin else 1, moves, 2 if skin or moves else 0, 1 if skin else 0, END)

# --- everything else -----------------------------------------------------------------------------
MAIN = {".mat": 2100000, ".mixer": 24100000, ".controller": 9100000, ".overrideController": 22100000, ".anim": 7400000, ".mask": 31900000, ".renderTexture": 8400000,
        ".physicMaterial": 13400000, ".physicsMaterial": 13400000, ".terrainlayer": 8574412962073106934, ".guiskin": 11400000, ".playable": 11400000, ".mesh": 4300000}
TEXT = (".txt", ".json", ".md", ".csv", ".xml", ".html", ".htm", ".bytes", ".yaml", ".fnt")
PICTURE = (".png", ".jpg", ".jpeg", ".tga", ".exr", ".hdr", ".psd", ".tif", ".tiff", ".bmp")

def native(path):
    s = open(path, encoding="utf-8", errors="ignore").read(1 << 20)
    found = [(int(c), int(i)) for c, i in re.findall(r"^--- !u!(\d+) &(-?\d+)", s, re.M)]
    want = MAIN.get(os.path.splitext(path)[1])
    if want is None or found and want not in [i for _, i in found]:
        whole = [i for c, i in found if i == c * 100000]
        want = 11400000 if 11400000 in [i for _, i in found] else whole[0] if whole else found[0][1] if found else want or 11400000
    return "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: %d\n%s" % (want, END)

def block(path):
    e = os.path.splitext(path)[1]; low = e.lower()
    if os.path.isdir(path): return "folderAsset: yes\n" + plain("DefaultImporter")
    if low == ".cs": return "MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n" + END
    if low == ".shader": return plain("ShaderImporter", "  defaultTextures: []\n  nonModifiableTextures: []\n  preprocessorOverride: 0\n")
    if low in (".hlsl", ".cginc", ".glslinc"): return plain("ShaderIncludeImporter")
    if low == ".compute": return plain("ComputeShaderImporter", "  preprocessorOverride: 0\n")
    if low == ".prefab": return plain("PrefabImporter")
    if low in PICTURE: return texture(path)
    if low in (".wav", ".ogg", ".mp3", ".aif", ".aiff", ".flac"): return sound(path)
    if low in (".fbx", ".obj"): return model(path)
    if low in TEXT: return plain("TextScriptImporter")
    if low == ".asmdef": return plain("AssemblyDefinitionImporter")
    if low == ".asmref": return plain("AssemblyDefinitionReferenceImporter")
    if low in (".ttf", ".otf"):
        return plain("TrueTypeFontImporter", "  serializedVersion: 4\n  fontSize: 16\n  forceTextureCase: -2\n  characterSpacing: 0\n  characterPadding: 1\n  includeFontData: 1\n"
            "  fontNames:\n  - %s\n  fallbackFontReferences: []\n  customCharacters: \n  fontRenderingMode: 0\n  ascentCalculationMode: 1\n  useLegacyBoundsCalculation: 0\n"
            "  shouldRoundAdvanceValue: 1\n" % os.path.splitext(os.path.basename(path))[0])
    if e in MAIN or low in (".asset", ".preset", ".lighting", ".shadervariants", ".spriteatlas", ".fontsettings", ".flare", ".cubemap", ".giparams"): return native(path)
    if low != ".unity": strange.append(path)
    return plain("DefaultImporter")
strange = []

hidden = lambda n: n.startswith(".") or n.endswith("~") or n.lower() == "cvs" or n.lower().endswith(".tmp")
def missing(root, project=None):
    for d, ds, fs in os.walk(root + "/Assets"):
        ds[:] = sorted(x for x in ds if not hidden(x))
        for n in ds + sorted(fs):
            p = (d + "/" + n).replace("\\", "/")
            if n.endswith(".meta") or hidden(n) or os.path.exists(p + ".meta"): continue
            if project and os.path.exists(project + p[len(root):] + ".meta"): continue
            yield p

def busy(root):
    """True while a Unity editor has this project open: it keeps its lock file to itself, nobody else can even read it."""
    p = root + "/Temp/UnityLockfile"
    if not os.path.exists(p): return False
    try: open(p, "rb").close(); return False      # left over from a crash
    except OSError: return True
STOP = "The Unity editor has %s open. Close it or wait for the import, then run this again. Nothing written."

def make(root, project=None, dry=True):
    made = []
    for p in list(missing(root, project)):
        text = "fileFormatVersion: 2\nguid: %s\n%s" % (uuid.uuid4().hex, block(p))
        if not dry: open(p + ".meta", "w", encoding="utf-8", newline="\n").write(text)
        made.append(p[len(root) + 1:])
    return made

if __name__ == "__main__":
    q = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter, allow_abbrev=False)
    q.add_argument("--overlay", nargs="+", default=[], metavar="NAME"); q.add_argument("--root", metavar="DIR"); q.add_argument("--quiet", action="store_true"); q.add_argument("--open", action="store_true")
    how = q.add_mutually_exclusive_group(); how.add_argument("--do", action="store_true"); how.add_argument("--dry", action="store_true", help="the default")
    o = q.parse_args()
    for r in [o.root.replace("\\", "/").rstrip("/")] if o.root else [WORK + n for n in o.overlay] or [PROJECT]:
        if not os.path.isdir(r + "/Assets"): sys.exit("no Assets in " + r)
        if o.do and not o.open and busy(r): sys.exit(STOP % r)
        made = make(r, None if r == PROJECT else PROJECT, not o.do)
        if not o.quiet:
            for m in made:
                note = ""
                if m.lower().endswith(PICTURE): t = texture(r + "/" + m); note = "%s %s" % (role(m), " ".join(re.findall(r"(?:maxTextureSize|textureType|alphaUsage|wrapU): \d+", t)[1:]))
                if m.lower().endswith((".wav", ".ogg", ".mp3")): note = "%.1f s" % seconds(r + "/" + m)
                print("%-90s %s" % (m, note))
        print("%s: %d .meta %s" % (r, len(made), "made" if o.do else "would be made, --do writes them"))
    for p in sorted(set(strange)): print("?? unknown kind, plain .meta: " + p)
