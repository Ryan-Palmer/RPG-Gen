# 360° look-around illustrations (#174): findings

Question (Ryan, 11 Dec): can a reader look around inside an illustration with the mouse, on the spot? Can FLUX.3
klein draw the scene as a 360° equirectangular panorama, in our art style?

## Answer: yes, better than expected

FLUX.3 klein, with no LoRA and no new model, draws usable equirectangular panoramas from a plain prompt. They
read correctly from inside, with straight walls, a proper horizon and a lane that runs on all round. Our engraving
style holds up too. Two problems, both fixed in this spike:

- **The left and right edges do not meet.** The colour step across the join was 24–40, against 5–11 between
  ordinary neighbouring columns. `seam.fsx` fixes it with a second ComfyUI pass: shift the picture by half its
  width, repaint a feathered 256 px strip over the old join (denoise 0.8), and paste only that strip back. Join
  step afterwards: 5–9, the same as anywhere else. Nothing shows in the viewer.
- **A file:// page cannot feed WebGL from an image file.** `serve.ps1` serves the folder on 127.0.0.1:5090 (the
  `panorama` entry in `.claude/launch.json`).

Not perfect:
- Straight down (the nadir), the cobbles pinch towards a point. Acceptable; a reader rarely looks there.
- engraving-2 drew a picture frame around itself, so it is a flat picture, not a panorama. The prompt should say
  "no border".
- Some pictures are more like a very wide view than a full circle (engraving-1-1536). Pick by eye, or with a
  vision check.

## Numbers

All with Gemma loaded (the normal play layout), ComfyUI started by dev.ps1:

- Whole-GPU peak: 25.3 GB, the same at 1536×768 and 2048×1024 (target 30.5 GB).
- One panorama: 12–14 s for the first of a prompt, 2–3 s for another seed of the same prompt.
- Seam repair: 6–15 s each.

| Picture | Join step before | After `seam.fsx` | Typical column step |
|---|---|---|---|
| photo-2-1536 | 23.7 | 6.0 | 6.9 |
| photo-1-2048 | 38.6 | 4.9 | 7.1 |
| watercolour-2-1536 | 26.2 | 7.0 | 8.7 |
| engraving-1-2048 | 39.6 | 9.4 | 10.6 |

(Mean absolute RGB difference, 0–255, between the first and last column; "typical" is the mean over ordinary
neighbouring columns.)

## Files

- `panorama.fsx`: draws the panoramas through the real `Illustrate.graph`, then writes `view.html` from
  `viewer.html`.
- `seam.fsx`: the seam repair, as its own ComfyUI graph (core nodes only).
- `viewer.html`: drag to look, scroll to zoom, "seam" marks the join, "flat" shows the whole picture. One WebGL
  quad, no library.
- `serve.ps1`: static server for the viewer.
- `results/`: viewer screenshots and the flat pictures. The full PNGs are in `I:\.cache\panorama` (not
  committed).

Run:
```
pwsh -File scripts/dev.ps1 up comfyui
dotnet fsi spikes/panorama/panorama.fsx I:/.cache/panorama small
dotnet fsi spikes/panorama/seam.fsx I:/.cache/panorama photo-2-1536
dotnet fsi spikes/panorama/panorama.fsx I:/.cache/panorama none
```
Then open the `panorama` launch entry (http://127.0.0.1:5090).

## If we want this in the storybook

- A "look around" mode on a page: the page's panorama in this viewer. The viewer is about 130 lines, so it
  would port to `web/src` as TypeScript.
- Draw the panorama from the page's `shot` and place, like a plate, plus the seam pass. That is about 20 s more
  GPU per page, so perhaps only for scene changes, or at the reader's request.
- The cast: people in a panorama would need the portrait references. Untested; this spike drew empty scenes.
