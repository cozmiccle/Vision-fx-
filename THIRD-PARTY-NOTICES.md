# Komponenty zewnętrzne

Vision korzysta z poniższych bibliotek i modeli. Każdy z nich podlega własnej licencji; pełne treści licencji znajdują się w repozytoriach źródłowych podanych niżej.

## Dołączane do aplikacji Windows (2.x; w 3.0 nadal: Softcam, RVM, OpenCvSharp, CommunityToolkit.Mvvm, ONNX Runtime DirectML)

| Komponent | Zastosowanie | Licencja | Źródło |
|---|---|---|---|
| Softcam | kamera wirtualna (filtr DirectShow) | MIT | https://github.com/tshino/softcam |
| Robust Video Matting (model `rvm_mobilenetv3_fp32.onnx`) | wycinanie osoby z tła | GPL-3.0 | https://github.com/PeterL1n/RobustVideoMatting |
| ONNX Runtime (DirectML) | uruchamianie modeli AI | MIT | https://github.com/microsoft/onnxruntime |
| OpenCvSharp | obróbka obrazu i wideo | Apache-2.0 | https://github.com/shimat/opencvsharp |
| OpenCV | obróbka obrazu i wideo (biblioteka natywna) | Apache-2.0 | https://github.com/opencv/opencv |
| CommunityToolkit.Mvvm | MVVM | MIT | https://github.com/CommunityToolkit/dotnet |

## Bundled with all desktop builds (3.0, Linux / macOS / Windows)

| Component | Purpose | License | Source |
|---|---|---|---|
| Avalonia | cross-platform UI | MIT | https://github.com/AvaloniaUI/Avalonia |
| Inter (via Avalonia.Fonts.Inter) | UI font | SIL OFL 1.1 | https://github.com/rsms/inter |
| SkiaSharp / HarfBuzzSharp (via Avalonia) | rendering | MIT | https://github.com/mono/SkiaSharp |
| ONNX Runtime (CPU; CoreML on macOS) | runs the matting model | MIT | https://github.com/microsoft/onnxruntime |
| OpenCvSharp4.official.runtime.linux-x64 | OpenCV native library, Linux (includes FFmpeg, LGPL) | Apache-2.0 | https://github.com/shimat/opencvsharp |
| OpenCvSharp4.runtime.osx_arm64 | OpenCV native library, macOS (community build, with Homebrew dependencies) | Apache-2.0 (and dependencies' licenses) | https://www.nuget.org/packages/OpenCvSharp4.runtime.osx_arm64 |

## Documentation assets

| Asset | License |
|---|---|
| `astronaut.png` from scikit-image (NASA portrait of Eileen Collins), used for the examples in `docs/` | public domain (NASA) |
| Built-in backgrounds Studio, Sunset, Night City | generated for this project (`tools/scripts/make_backgrounds.py`), GPL-3.0 with the project |

## Uwagi

- Softcam zawiera bibliotekę DirectShow Base Classes z Microsoft Windows Samples (licencja MIT).
- Model Robust Video Matting jest udostępniany na licencji GPL-3.0; z tego powodu cały projekt Vision jest udostępniany na tej samej licencji.
