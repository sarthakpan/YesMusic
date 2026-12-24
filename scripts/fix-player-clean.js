const fs = require('fs');
const path = 'D:/Projects/YesMusic/app/YesMusic/Ui/PlayerScreen.cs';
let s = fs.readFileSync(path, 'utf8');

// 1. Clean up CheckSegments and SyncSkipPill
s = s.replace(/private void CheckSegments\(DateTime now\) \{[\s\S]*?private void SkipTo\(SkipSegment s\)/m,
`private void CheckSegments(DateTime now) { }

        private void SkipTo(SkipSegment s)`);

// 2. Clean up ShowChrome
s = s.replace(/private void ShowChrome\(Focus target\) \{[\s\S]*?private void HideChrome\(\)/m,
`private void ShowChrome(Focus target)
        {
            chrome.Show();
            chromeUntil = DateTime.Now.AddSeconds(App.Config.Player.OsdTimeoutSeconds);
            if (target != Focus.Hidden) focus = target;
            slide = Widgets.Slide(chrome, 0, 0, slide, 220);
            RefreshButtons();
            RefreshChips();
            bool onTimeline = focus == Focus.Timeline;
            playhead.Scale = onTimeline ? new Vector3(1.6f, 1.6f, 1f) : Vector3.One;
            track.SizeHeight = onTimeline ? 10 : 6;
            progressFill.SizeHeight = track.SizeHeight;
            UpdateChrome(DateTime.Now);
        }

        private void HideChrome()`);

// 3. Clean up HideChrome
s = s.replace(/private void HideChrome\(\) \{[\s\S]*?private void RefreshButtons\(\)/m,
`private void HideChrome()
        {
            focus = Focus.Hidden;
            chrome.Hide();
            chrome.PositionY = 0;
            tooltip.Hide();
        }

        private void RefreshButtons()`);

// 4. Remove suggestions from Down key handler
s = s.replace(/case "Down":\s+if \(queueRowViews\.Count > 0\)[\s\S]*?else if \(suggestions != null && suggestions\.Count > 0\)\s+\{\s+focus = Focus\.Suggestions;\s+\}\s+break;/m,
`case "Down":
                            if (queueRowViews.Count > 0)
                            {
                                focus = Focus.Queue;
                                RefreshButtons();
                                RefreshQueue();
                                return true;
                            }
                            break;`);

// 5. Remove Focus.Suggestions case
s = s.replace(/case Focus\.Suggestions:[\s\S]*?return true;[\s\S]*?case Focus\.Panel:/m, `case Focus.Panel:`);

// 6. Fix references to skipButton and offered logic
s = s.replace(/offered != null/g, 'offered != null && false');
s = s.replace(/Activate\(Action\.Skip\);/g, 'SkipTo(offered);');
s = s.replace(/skipButton\./g, 'if (false) skipButton.');
s = s.replace(/buttons\.IndexOf\(skipButton\)/g, 'buttons.IndexOf(playButton)');

fs.writeFileSync(path, s, 'utf8');
console.log('Cleaned PlayerScreen.cs successfully!');
