/* Offline ISO/IEC 18004 QR Code SVG Generator (Byte mode, ECC-M, Versions 1-8, zero dependencies) */
(function (global) {
  "use strict";

  // Version 1-8 ECC-M specs: [totalDataBytes, ecBytesPerBlock, group1Blocks, group1Data, group2Blocks, group2Data, alignCenters]
  const VERSION_SPECS = {
    1: [16, 10, 1, 16, 0, 0, []],
    2: [28, 16, 1, 28, 0, 0, [6, 18]],
    3: [44, 26, 1, 44, 0, 0, [6, 22]],
    4: [64, 18, 2, 32, 0, 0, [6, 26]],
    5: [86, 24, 2, 43, 0, 0, [6, 30]],
    6: [108, 16, 4, 27, 0, 0, [6, 34]],
    7: [124, 18, 4, 31, 0, 0, [6, 22, 38]],
    8: [154, 22, 2, 38, 2, 39, [6, 24, 42]]
  };

  // GF(256) with primitive polynomial 0x11D
  const GF_EXP = new Uint8Array(512);
  const GF_LOG = new Uint8Array(256);
  (function initGalois() {
    let x = 1;
    for (let i = 0; i < 255; i++) {
      GF_EXP[i] = x;
      GF_LOG[x] = i;
      x <<= 1;
      if (x & 0x100) x ^= 0x11d;
    }
    for (let i = 255; i < 512; i++) GF_EXP[i] = GF_EXP[i - 255];
  })();

  function gfMul(a, b) {
    if (a === 0 || b === 0) return 0;
    return GF_EXP[GF_LOG[a] + GF_LOG[b]];
  }

  function rsGeneratorPoly(degree) {
    let poly = [1];
    for (let i = 0; i < degree; i++) {
      const next = new Array(poly.length + 1).fill(0);
      const factor = GF_EXP[i];
      for (let j = 0; j < poly.length; j++) {
        next[j] ^= poly[j];
        next[j + 1] ^= gfMul(poly[j], factor);
      }
      poly = next;
    }
    return poly;
  }

  function rsEncode(data, ecLen) {
    const gen = rsGeneratorPoly(ecLen);
    const rem = new Uint8Array(ecLen);
    for (let i = 0; i < data.length; i++) {
      const factor = data[i] ^ rem[0];
      for (let j = 0; j < ecLen - 1; j++) rem[j] = rem[j + 1];
      rem[ecLen - 1] = 0;
      if (factor !== 0) {
        for (let j = 0; j < ecLen; j++) {
          rem[j] ^= gfMul(gen[j + 1], factor);
        }
      }
    }
    return rem;
  }

  function utf8Bytes(str) {
    if (typeof TextEncoder !== "undefined") {
      return Array.from(new TextEncoder().encode(str));
    }
    const out = [];
    for (let i = 0; i < str.length; i++) {
      const c = str.charCodeAt(i);
      if (c < 0x80) out.push(c);
      else if (c < 0x800) out.push(0xc0 | (c >> 6), 0x80 | (c & 0x3f));
      else out.push(0xe0 | (c >> 12), 0x80 | ((c >> 6) & 0x3f), 0x80 | (c & 0x3f));
    }
    return out;
  }

  function chooseVersion(byteLen) {
    for (let v = 1; v <= 8; v++) {
      // Byte mode header: 4 bits mode + 8 bits length (for versions 1-9) = 12 bits -> need byteLen + 2 <= totalDataBytes
      const cap = VERSION_SPECS[v][0];
      if (byteLen + 2 <= cap) return v;
    }
    throw new Error("QR payload too long (max 152 bytes)");
  }

  function buildCodewords(bytes, version) {
    const [totalData, ecLen, g1Count, g1Data, g2Count, g2Data] = VERSION_SPECS[version];
    const bits = [];
    const pushBits = (val, len) => {
      for (let i = len - 1; i >= 0; i--) bits.push((val >> i) & 1);
    };

    pushBits(0b0100, 4); // Byte mode
    pushBits(bytes.length, 8); // Character count (V1-9)
    for (let i = 0; i < bytes.length; i++) pushBits(bytes[i], 8);

    const maxBits = totalData * 8;
    const termLen = Math.min(4, maxBits - bits.length);
    for (let i = 0; i < termLen; i++) bits.push(0);
    while (bits.length % 8 !== 0) bits.push(0);

    const dataBytes = [];
    for (let i = 0; i < bits.length; i += 8) {
      let b = 0;
      for (let j = 0; j < 8; j++) b = (b << 1) | bits[i + j];
      dataBytes.push(b);
    }
    const pads = [0xec, 0x11];
    let padIdx = 0;
    while (dataBytes.length < totalData) {
      dataBytes.push(pads[padIdx & 1]);
      padIdx++;
    }

    const blocks = [];
    let offset = 0;
    for (let i = 0; i < g1Count; i++) {
      const slice = dataBytes.slice(offset, offset + g1Data);
      offset += g1Data;
      blocks.push({ data: slice, ec: rsEncode(slice, ecLen) });
    }
    for (let i = 0; i < g2Count; i++) {
      const slice = dataBytes.slice(offset, offset + g2Data);
      offset += g2Data;
      blocks.push({ data: slice, ec: rsEncode(slice, ecLen) });
    }

    const interleaved = [];
    const maxDataLen = Math.max(g1Data, g2Data);
    for (let i = 0; i < maxDataLen; i++) {
      for (let b = 0; b < blocks.length; b++) {
        if (i < blocks[b].data.length) interleaved.push(blocks[b].data[i]);
      }
    }
    for (let i = 0; i < ecLen; i++) {
      for (let b = 0; b < blocks.length; b++) {
        interleaved.push(blocks[b].ec[i]);
      }
    }
    return interleaved;
  }

  function computeFormatBits(mask) {
    // EC level M = 0b00
    const data = (0b00 << 3) | (mask & 7);
    let rem = data << 10;
    for (let i = 4; i >= 0; i--) {
      if ((rem >> (i + 10)) & 1) rem ^= 0x537 << i;
    }
    return ((data << 10) | rem) ^ 0x5412;
  }

  function computeVersionBits(version) {
    let rem = version << 12;
    for (let i = 5; i >= 0; i--) {
      if ((rem >> (i + 12)) & 1) rem ^= 0x1f25 << i;
    }
    return (version << 12) | rem;
  }

  function makeMatrix(version, codewords) {
    const size = version * 4 + 17;
    const mods = Array.from({ length: size }, () => new Uint8Array(size));
    const isFunc = Array.from({ length: size }, () => new Uint8Array(size));

    const setFunc = (r, c, dark) => {
      if (r < 0 || c < 0 || r >= size || c >= size) return;
      mods[r][c] = dark ? 1 : 0;
      isFunc[r][c] = 1;
    };

    const drawFinder = (top, left) => {
      for (let dr = -1; dr <= 7; dr++) {
        for (let dc = -1; dc <= 7; dc++) {
          const r = top + dr;
          const c = left + dc;
          if (r < 0 || c < 0 || r >= size || c >= size) continue;
          const inOuter = dr >= 0 && dr <= 6 && dc >= 0 && dc <= 6;
          const isBorder = dr === 0 || dr === 6 || dc === 0 || dc === 6;
          const isCore = dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4;
          setFunc(r, c, inOuter && (isBorder || isCore));
        }
      }
    };

    drawFinder(0, 0);
    drawFinder(0, size - 7);
    drawFinder(size - 7, 0);

    // Timing patterns
    for (let i = 8; i < size - 8; i++) {
      setFunc(6, i, i % 2 === 0);
      setFunc(i, 6, i % 2 === 0);
    }

    // Alignment patterns
    const centers = VERSION_SPECS[version][6];
    for (let i = 0; i < centers.length; i++) {
      for (let j = 0; j < centers.length; j++) {
        const cr = centers[i];
        const cc = centers[j];
        if ((i === 0 && j === 0) || (i === 0 && j === centers.length - 1) || (i === centers.length - 1 && j === 0)) {
          continue;
        }
        for (let dr = -2; dr <= 2; dr++) {
          for (let dc = -2; dc <= 2; dc++) {
            const d = Math.max(Math.abs(dr), Math.abs(dc));
            setFunc(cr + dr, cc + dc, d !== 1);
          }
        }
      }
    }

    // Reserve format info areas & dark module
    for (let i = 0; i < 9; i++) {
      if (!isFunc[8][i]) setFunc(8, i, false);
      if (!isFunc[i][8]) setFunc(i, 8, false);
    }
    for (let i = 0; i < 8; i++) {
      setFunc(8, size - 1 - i, false);
      setFunc(size - 1 - i, 8, false);
    }
    setFunc(size - 8, 8, true);

    // Version info for version >= 7
    if (version >= 7) {
      const vBits = computeVersionBits(version);
      for (let i = 0; i < 18; i++) {
        const bit = ((vBits >> i) & 1) === 1;
        const a = Math.floor(i / 3);
        const b = size - 11 + (i % 3);
        setFunc(a, b, bit);
        setFunc(b, a, bit);
      }
    }

    // Place data + EC bits in standard zig-zag order
    const totalBits = codewords.length * 8;
    let bitIdx = 0;
    let upward = true;
    for (let right = size - 1; right >= 1; right -= 2) {
      if (right === 6) right = 5;
      for (let step = 0; step < size; step++) {
        const r = upward ? size - 1 - step : step;
        for (let dx = 0; dx < 2; dx++) {
          const c = right - dx;
          if (isFunc[r][c]) continue;
          let dark = 0;
          if (bitIdx < totalBits) {
            dark = (codewords[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1;
          }
          mods[r][c] = dark;
          bitIdx++;
        }
      }
      upward = !upward;
    }

    return { size, mods, isFunc };
  }

  function maskCondition(mask, r, c) {
    switch (mask) {
      case 0: return (r + c) % 2 === 0;
      case 1: return r % 2 === 0;
      case 2: return c % 3 === 0;
      case 3: return (r + c) % 3 === 0;
      case 4: return (Math.floor(r / 2) + Math.floor(c / 3)) % 2 === 0;
      case 5: return ((r * c) % 2) + ((r * c) % 3) === 0;
      case 6: return (((r * c) % 2) + ((r * c) % 3)) % 2 === 0;
      case 7: return (((r + c) % 2) + ((r * c) % 3)) % 2 === 0;
      default: return false;
    }
  }

  function applyMaskAndFormat(base, mask) {
    const { size, mods, isFunc } = base;
    const out = Array.from({ length: size }, (_, r) => {
      const row = new Uint8Array(size);
      for (let c = 0; c < size; c++) {
        row[c] = isFunc[r][c] ? mods[r][c] : (mods[r][c] ^ (maskCondition(mask, r, c) ? 1 : 0));
      }
      return row;
    });

    const fmt = computeFormatBits(mask);
    for (let i = 0; i <= 5; i++) out[8][i] = (fmt >> (14 - i)) & 1;
    out[8][7] = (fmt >> 8) & 1;
    out[8][8] = (fmt >> 7) & 1;
    out[7][8] = (fmt >> 6) & 1;
    for (let i = 0; i <= 5; i++) out[5 - i][8] = (fmt >> (5 - i)) & 1;

    for (let i = 0; i < 8; i++) out[8][size - 1 - i] = (fmt >> i) & 1;
    for (let i = 0; i < 7; i++) out[size - 1 - i][8] = (fmt >> (14 - i)) & 1;
    out[size - 8][8] = 1;

    return out;
  }

  function penaltyScore(grid) {
    const n = grid.length;
    let score = 0;

    // Rule 1: adjacent modules in row/col
    for (let r = 0; r < n; r++) {
      let runVal = grid[r][0], runLen = 1;
      for (let c = 1; c < n; c++) {
        if (grid[r][c] === runVal) runLen++;
        else {
          if (runLen >= 5) score += 3 + (runLen - 5);
          runVal = grid[r][c];
          runLen = 1;
        }
      }
      if (runLen >= 5) score += 3 + (runLen - 5);
    }
    for (let c = 0; c < n; c++) {
      let runVal = grid[0][c], runLen = 1;
      for (let r = 1; r < n; r++) {
        if (grid[r][c] === runVal) runLen++;
        else {
          if (runLen >= 5) score += 3 + (runLen - 5);
          runVal = grid[r][c];
          runLen = 1;
        }
      }
      if (runLen >= 5) score += 3 + (runLen - 5);
    }

    // Rule 2: 2x2 blocks
    let dark = 0;
    for (let r = 0; r < n; r++) {
      for (let c = 0; c < n; c++) {
        dark += grid[r][c];
        if (r < n - 1 && c < n - 1) {
          const v = grid[r][c];
          if (v === grid[r][c + 1] && v === grid[r + 1][c] && v === grid[r + 1][c + 1]) score += 3;
        }
      }
    }

    // Rule 4: dark ratio balance
    const k = Math.floor(Math.abs(dark * 20 - n * n * 10) / (n * n));
    score += k * 10;
    return score;
  }

  function encodeMatrix(text) {
    const bytes = utf8Bytes(String(text || ""));
    const version = chooseVersion(bytes.length);
    const codewords = buildCodewords(bytes, version);
    const base = makeMatrix(version, codewords);

    let bestGrid = null;
    let bestScore = Infinity;
    for (let m = 0; m < 8; m++) {
      const candidate = applyMaskAndFormat(base, m);
      const sc = penaltyScore(candidate);
      if (sc < bestScore) {
        bestScore = sc;
        bestGrid = candidate;
      }
    }
    return { version, size: base.size, modules: bestGrid };
  }

  function toSvg(text, opts) {
    const cfg = opts || {};
    const quiet = cfg.quietZone != null ? cfg.quietZone : 3;
    const fg = cfg.fg || "#0f172a";
    const bg = cfg.bg || "#ffffff";
    const { size, modules } = encodeMatrix(text);
    const dim = size + quiet * 2;
    const parts = [];
    for (let r = 0; r < size; r++) {
      let c = 0;
      while (c < size) {
        if (modules[r][c]) {
          const start = c;
          while (c < size && modules[r][c]) c++;
          parts.push(`M${start + quiet},${r + quiet}h${c - start}v1h-${c - start}z`);
        } else {
          c++;
        }
      }
    }
    return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${dim} ${dim}" shape-rendering="crispEdges" role="img" aria-label="QR Code"><rect width="${dim}" height="${dim}" fill="${bg}"/><path fill="${fg}" d="${parts.join("")}"/></svg>`;
  }

  global.HaloDeckQR = { encodeMatrix, toSvg };
})(typeof window !== "undefined" ? window : globalThis);
