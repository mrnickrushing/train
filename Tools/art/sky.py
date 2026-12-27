#!/usr/bin/env python3
"""Cloud layer for the sky from a CC0 HDRI (free): Assets/Resources/Textures/sky_clouds.png, latitude-longitude, upper
half only. R = how lit the cloud is (0.5 = as bright as white paper in the sun), G = how much cloud covers the blue.
Sky.shader lays it over the day-night gradient, so the real clouds take the hour's colours and show in reflections.

  python3 Tools/art/sky.py <kloofendal_48d_partly_cloudy_puresky_2k.hdr>   (polyhaven.com, CC0)
"""
import os
import sys

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
im = cv2.imread(sys.argv[1], cv2.IMREAD_UNCHANGED).astype("f4")
h, w = im.shape[:2]
im = im[: h // 2]  # above the horizon
b, g, r = im[..., 0], im[..., 1], im[..., 2]
lum = 0.2126 * r + 0.7152 * g + 0.0722 * b
v, u = np.mgrid[0 : h // 2, 0:w].astype("f4")
el, az = np.pi / 2 - (v + 0.5) / h * np.pi, (u + 0.5) / w * 2 * np.pi

# The photo's own sun is dropped (the game has one that moves): find it, and pull its glare back toward the clear sky.
sv, su = np.unravel_index(np.argmax(cv2.GaussianBlur(lum, (0, 0), 3)), lum.shape)
se, sa = el[sv, su], az[sv, su]
ang = np.degrees(np.arccos(np.clip(np.sin(el) * np.sin(se) + np.cos(el) * np.cos(se) * np.cos(az - sa), -1, 1)))
glare = np.exp(-((ang / 11) ** 2))

# Cloud is grey where clear sky is blue; the haze near the horizon is grey too, so each height has its own zero.
grey = r / np.maximum(b, 1e-4)
clear = cv2.GaussianBlur(np.repeat(np.percentile(grey, 12, axis=1)[:, None], w, 1).astype("f4"), (0, 0), 12)
cover = np.clip((grey - clear - 0.07) / (0.95 - clear).clip(0.18, 1) * 1.5, 0, 1)
cover *= (1 - glare) * np.clip(el / np.radians(3), 0, 1)
# Clouds near the photo's sun are many times brighter: level each part of the sky, keeping lit tops and shaded bellies.
near = cv2.GaussianBlur(lum * cover, (0, 0), 70) / np.maximum(cv2.GaussianBlur(cover, (0, 0), 70), 1e-3)
light = np.clip(0.8 * lum / np.maximum(near, 1e-3), 0, 2) * (1 - glare) + 0.8 * glare
light = np.where(cover > 0.02, light, 0.8)

out = np.zeros((512, 2048, 3), "u1")
out[..., 2] = np.clip(cv2.resize(light, (2048, 512), interpolation=cv2.INTER_AREA) * 127, 0, 255)
out[..., 1] = np.clip(cv2.resize(cover, (2048, 512), interpolation=cv2.INTER_AREA) * 255, 0, 255)
cv2.imwrite(os.path.join(ROOT, "Assets", "Resources", "Textures", "sky_clouds.png"), out)
print("sun at", np.degrees(se), np.degrees(sa), "cover", cover.mean())
