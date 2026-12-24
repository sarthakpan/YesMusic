const fs = require('fs');
const p = 'D:/Projects/YesMusic/app/YesMusic/Ui/PlayerScreen.cs';
let c = fs.readFileSync(p, 'utf8');

// Remove duplicate CheckSegments empty definition
c = c.replace('        private void CheckSegments(DateTime now) { }\n\n        private void CheckSegments(DateTime now) { }', '        private void CheckSegments(DateTime now) { }');
c = c.replace('        private void CheckSegments(DateTime now) { }\r\n\r\n        private void CheckSegments(DateTime now) { }', '        private void CheckSegments(DateTime now) { }');

// Clean up skipButton references in CheckSegments
c = c.replace(/if \(offered != null && false && false\)\s*\{\s*offered = null;\s*if \(false\) if \(false\) skipButton\.Available = false;\s*LayoutRightButtons\(\);\s*SyncSkipPill\(\);\s*if \(focus == Focus\.Buttons && buttons\[buttonIndex\] == skipButton\)\s*\{\s*buttonIndex = buttons\.IndexOf\(playButton\);\s*RefreshButtons\(\);\s*\}\s*\}/g,
'if (offered != null && false) { offered = null; }');

// Clean up offered = current block
c = c.replace(/                offered = current;\s*if \(false\) if \(false\) skipButton\.Label\.Text = T\("Skip: \{0\}", label\);\s*if \(false\) if \(false\) skipButton\.Available = true;/g,
'                offered = current;');

// Clean up SkipTo method
c = c.replace(/if \(false\) if \(false\) skipButton\.Available = false;\s*LayoutRightButtons\(\);\s*SyncSkipPill\(\);/g, '');

// Remove remaining SyncSkipPill calls
c = c.replace(/SyncSkipPill\(\);\s*/g, '');

fs.writeFileSync(p, c, 'utf8');
console.log('Fixed PlayerScreen.cs cleanup successfully!');
