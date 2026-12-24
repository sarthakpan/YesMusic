const fs = require('fs');
const path = require('path');

function walk(dir) {
    let results = [];
    const list = fs.readdirSync(dir);
    list.forEach(file => {
        file = path.join(dir, file);
        const stat = fs.statSync(file);
        if (stat && stat.isDirectory()) {
            results = results.concat(walk(file));
        } else if (file.endsWith('.cs')) {
            results.push(file);
        }
    });
    return results;
}

const dir = 'D:\\Projects\\YesMusic\\app\\YesMusic';
const files = walk(dir);

const replacements = [
    [/â—€ â–¶/g, 'Left/Right'],
    [/â—€/g, '<'],
    [/â–¶/g, '>'],
    [/â–²â–¼/g, 'Up/Down'],
    [/â— \s*/g, '• '],
    [/â—/g, '• '],
    [/â€¦/g, '...'],
    [/â€¢/g, '•'],
    [/Â·/g, '•'],
    [/âˆ’/g, '-'],
    [/â€“/g, '-']
];

let total = 0;
for (const f of files) {
    let content = fs.readFileSync(f, 'utf8');
    let changed = false;
    for (const [pattern, rep] of replacements) {
        if (pattern.test(content)) {
            content = content.replace(pattern, rep);
            changed = true;
        }
    }
    if (changed) {
        fs.writeFileSync(f, content, 'utf8');
        total++;
        console.log('Fixed:', path.basename(f));
    }
}
console.log(`Finished fixing ${total} files.`);
