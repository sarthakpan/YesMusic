// Fix mojibake: UTF-8 bytes were misinterpreted as Windows-1252, then re-saved as UTF-8.
// Strategy: Read the raw bytes of each file. They ARE valid UTF-8, but the text content
// contains "double-encoded" sequences. We use string-level replacement to fix it.
const fs = require('fs');
const path = require('path');

// Windows-1252 to Unicode mapping for bytes 0x80-0x9F (the range where CP1252 differs from Latin-1)
const cp1252 = {
  0x80: 0x20AC, 0x82: 0x201A, 0x83: 0x0192, 0x84: 0x201E, 0x85: 0x2026,
  0x86: 0x2020, 0x87: 0x2021, 0x88: 0x02C6, 0x89: 0x2030, 0x8A: 0x0160,
  0x8B: 0x2039, 0x8C: 0x0152, 0x8E: 0x017D, 0x91: 0x2018, 0x92: 0x2019,
  0x93: 0x201C, 0x94: 0x201D, 0x95: 0x2022, 0x96: 0x2013, 0x97: 0x2014,
  0x98: 0x02DC, 0x99: 0x2122, 0x9A: 0x0161, 0x9B: 0x203A, 0x9C: 0x0153,
  0x9E: 0x017E, 0x9F: 0x0178,
};

// Build reverse map: Unicode codepoint -> CP1252 byte value
const unicodeToCp1252 = {};
for (const [byte, uni] of Object.entries(cp1252)) {
  unicodeToCp1252[uni] = parseInt(byte);
}

function fixMojibake(text) {
  // Strip BOM if present
  if (text.charCodeAt(0) === 0xFEFF) text = text.substring(1);

  // Convert each character back to the byte it represents in Windows-1252
  const bytes = [];
  for (let i = 0; i < text.length; i++) {
    const code = text.charCodeAt(i);
    if (code <= 0x7F) {
      bytes.push(code);
    } else if (code <= 0xFF) {
      // Latin-1 range: byte value == codepoint
      bytes.push(code);
    } else if (unicodeToCp1252[code] !== undefined) {
      // Windows-1252 special range (0x80-0x9F mapped chars)
      bytes.push(unicodeToCp1252[code]);
    } else {
      // Character not in CP1252 — encode as UTF-8 directly (it's a legitimate char)
      const buf = Buffer.from(String.fromCodePoint(code), 'utf8');
      for (const b of buf) bytes.push(b);
    }
  }
  const buf = Buffer.from(bytes);
  // Decode, replacing invalid sequences rather than failing
  const result = buf.toString('utf8');
  // If we still have double-encoding markers, it didn't work
  if (result === text) return null;
  return result;
}

// Detect if text has mojibake: look for Ã followed by a byte in the C3 range pattern
function hasMojibake(text) {
  // Classic double-UTF8-as-CP1252 patterns:
  // \u00C3 followed by chars that map to 0x80-0xBF range
  for (let i = 0; i < text.length - 1; i++) {
    const c = text.charCodeAt(i);
    const n = text.charCodeAt(i + 1);
    // Ã (0xC3) followed by a char whose CP1252 byte would be 0x80-0xBF
    if (c === 0xC3) {
      // Next char represents a byte 0x80-0xBF in CP1252
      const nByte = n <= 0xFF ? n : (unicodeToCp1252[n] || 0);
      if (nByte >= 0x80 && nByte <= 0xBF) return true;
    }
    // Â (0xC2) followed by non-breaking space or similar
    if (c === 0xC2 && n >= 0xA0 && n <= 0xFF) return true;
    // Ä (0xC4) or Å (0xC5) followed by specific patterns (Czech diacritics)
    if ((c === 0xC4 || c === 0xC5) && n >= 0x80 && n <= 0xFF) return true;
  }
  return false;
}

function walkDir(dir) {
  const entries = fs.readdirSync(dir, { withFileTypes: true });
  for (const e of entries) {
    const full = path.join(dir, e.name);
    if (e.isDirectory() && !['bin','obj','lib','res'].includes(e.name)) {
      walkDir(full);
    } else if (e.isFile() && e.name.endsWith('.cs')) {
      const content = fs.readFileSync(full, 'utf8');
      if (hasMojibake(content)) {
        const fixed = fixMojibake(content);
        if (fixed && fixed !== content) {
          fs.writeFileSync(full, fixed, 'utf8');
          console.log('Fixed: ' + path.relative('d:\\Projects\\YesMusic', full));
        } else {
          console.log('Could not fix: ' + path.relative('d:\\Projects\\YesMusic', full));
        }
      } else {
        console.log('Clean: ' + path.relative('d:\\Projects\\YesMusic', full));
      }
    }
  }
}

walkDir('d:\\Projects\\YesMusic\\app\\YesMusic');
console.log('\nDone!');
