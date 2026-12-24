const fs = require('fs');
let s = fs.readFileSync('D:/Projects/YesMusic/app/YesMusic/Ui/PlayerScreen.cs', 'utf8');

// Replace MetaLine
const oldMetaLineRegex = /\/\/ \"1,2 M de vues[\s\S]*?return views\.Length > 0 && date\.Length > 0 \? views \+ \"  •  \" \+ date : views \+ date;\n        \}/;
const newMetaLine = `private string MetaLine()
        {
            if (details != null && !string.IsNullOrEmpty(details.Channel)) return details.Channel;
            if (!string.IsNullOrEmpty(item.Channel)) return item.Channel;
            return T("Music Track");
        }`;

s = s.replace(oldMetaLineRegex, newMetaLine);
fs.writeFileSync('D:/Projects/YesMusic/app/YesMusic/Ui/PlayerScreen.cs', s, 'utf8');
console.log('PlayerScreen updated successfully!');
