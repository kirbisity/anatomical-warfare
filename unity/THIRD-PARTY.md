# Third-party code in the Unity port

Code derived from others' work, with the notices its licences ask to be kept. Adopted with the user's approval (PARITY D26, 2026-12-05).

## fdlibm, as ported in V8 (`Assets/Hacs/Sim/Core/Foundation/V8Ieee754.cs`)

A C# port, operation for operation, of V8's `src/base/ieee754.cc` (V8 12.4, as in Node 22.23.5): sin, cos, tan, asin, acos, atan, atan2,
exp, log, log2, log10, cbrt, tanh (with expm1) and pow. V8's file is its port of Sun's fdlibm (log2, cbrt and k_log1p from FreeBSD's msun,
which carries the same notice). Written for the port from the published algorithms and proved bit for bit against Node
(`Tools~/golden/v8ieee.mjs`); no V8 or fdlibm file is copied into the repository. The Viewer's `Armour/Loft/V8Math.cs` calls it.

fdlibm's notice:

```
Copyright (C) 1993-2004 by Sun Microsystems, Inc. All rights reserved.

Developed at SunSoft, a Sun Microsystems, Inc. business.
Permission to use, copy, modify, and distribute this
software is freely granted, provided that this notice
is preserved.
```

V8's notice (BSD-3-Clause), for its changes to that code:

```
Copyright 2016 the V8 project authors. All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:

    * Redistributions of source code must retain the above copyright
      notice, this list of conditions and the following disclaimer.
    * Redistributions in binary form must reproduce the above
      copyright notice, this list of conditions and the following
      disclaimer in the documentation and/or other materials provided
      with the distribution.
    * Neither the name of Google Inc. nor the names of its
      contributors may be used to endorse or promote products derived
      from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT
OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## Math.hypot, as V8 computes it (`Assets/Hacs/Sim/Core/Foundation/JsMath.cs` Hypot)

The algorithm of V8's Torque builtin `MathHypot` (`src/builtins/math.tq`: the arguments divided by the largest, squared and summed with Kahan
compensation), under the V8 BSD-3-Clause notice above.
