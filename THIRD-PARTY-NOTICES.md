# Third-party notices

## AsciiCanvas

`src/AsciiCanvas.Core`, `src/AsciiCanvas.Avalonia` and `tests/AsciiCanvas.Core.Tests` come from AsciiCanvas
(https://github.com/artstisen/AsciiCanvas), changed for Tileset Monk; see [docs/ASCIICANVAS.md](docs/ASCIICANVAS.md).
AsciiCanvas is licensed under the MIT License:

```
MIT License

Copyright (c) 2026 Lars Brandt Stisen

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Fonts

`AsciiCanvas.Avalonia` embeds two monospaced fonts so the canvas looks the same on every platform. Both are licensed
under the SIL Open Font License 1.1, which allows use and redistribution in any project. The fonts are unmodified; the
license texts are embedded in the assembly next to them.

### Cascadia Mono (default)

- Files: `src/AsciiCanvas.Avalonia/Assets/Fonts/CascadiaMono-{Regular,Bold,Italic,BoldItalic}.ttf`
- Version: Cascadia Code 2407.24 (static fonts)
- Source: https://github.com/microsoft/cascadia-code
- Copyright (c) 2019 - Present, Microsoft Corporation, with Reserved Font Name Cascadia Code.
- License: [OFL-CascadiaMono.txt](src/AsciiCanvas.Avalonia/Assets/Fonts/OFL-CascadiaMono.txt)

### JetBrains Mono

- Files: `src/AsciiCanvas.Avalonia/Assets/Fonts/JetBrainsMono-{Regular,Bold,Italic,BoldItalic}.ttf`
- Version: 2.304 (static fonts)
- Source: https://github.com/JetBrains/JetBrainsMono
- Copyright 2020 The JetBrains Mono Project Authors
- License: [OFL-JetBrainsMono.txt](src/AsciiCanvas.Avalonia/Assets/Fonts/OFL-JetBrainsMono.txt)

Replacing the fonts with modified versions requires a different font name under the license.
