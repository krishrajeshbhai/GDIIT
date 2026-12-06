# FitBeasts GO

Android AR exergame built in Unity 2022.3.40f1 (URP, AR Foundation/ARCore, MediaPipe BlazePose). Walk to creatures on a real map, capture them in AR, then complete a pose-verified exercise challenge. Package: `com.fitbeasts.go`.

## Repo layout
- `Assets/`, `Packages/`, `ProjectSettings/` – the Unity project (game code is in `Assets/_Project/`).
- `paper/` – IEEE term paper (LaTeX, pdfLaTeX): `main.tex`, figures, preview PDF.
- `analysis/` – Colab notebook + anonymised pilot-study ratings that reproduce the paper's statistics.
- `media/` – gameplay sample video (simulated body pose).

## Getting started (teammates)
1. Install **Unity 2022.3.40f1** with Android Build Support (JDK, SDK, NDK).
2. `git clone https://github.com/krishrajeshbhai/GDIIT.git`
3. Download `com.github.homuler.mediapipe-0.16.3.tgz` from the repo's **Releases** page and put it in `Packages/` (too large for git).
4. Open the folder in Unity Hub. The first import takes a while.
5. Build: File → Build Settings → Android → Build. APKs are not committed; attach test builds to Releases.

## Team workflow
- Never commit to `main` directly: create a branch (`git checkout -b feature/<name>`), push, and open a pull request.
- Commit the `.meta` files together with their assets.
- Scenes and prefabs are hard to merge: tell the team before editing the same scene.
- Run the EditMode tests (Window → General → Test Runner) before opening a PR.
