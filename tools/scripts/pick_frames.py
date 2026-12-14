"""For each effect folder of frames (from `vision-render frames`), print the frame that shows the effect best:
the one most different from both the plain 'visible' frame and the 'gone' (background only) frame."""
import os, sys
import numpy as np
from PIL import Image

root = sys.argv[1]
for style in sorted(os.listdir(root)):
    files = sorted(os.listdir(os.path.join(root, style)))
    imgs = [np.asarray(Image.open(os.path.join(root, style, f)).convert("RGB").resize((160, 90)), np.float32) for f in files]
    first = imgs[0]
    # 'gone' = the frame least like the first one after the vanish
    gone = max(imgs, key=lambda im: np.abs(im - first).mean())
    half = len(imgs) // 2  # only look at the vanish half
    score = [min(np.abs(im - first).mean(), np.abs(im - gone).mean()) for im in imgs[:half]]
    print(style, files[int(np.argmax(score))])
