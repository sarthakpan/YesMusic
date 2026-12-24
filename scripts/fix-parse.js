const fs = require('fs');
const path = 'D:/Projects/YesMusic/app/YesMusic/Data/YouTube.cs';
let s = fs.readFileSync(path, 'utf8');

let start = s.indexOf('private static FeedPage ParseMusicBrowse(object root)');
let end = s.indexOf('private static List<object> GetAllRenderers(object obj)');

let newCode = `private static FeedPage ParseMusicBrowse(object root)
        {
            var page = new FeedPage();
            if (root == null) return page;

            object contents = Json.Obj(root, "contents");
            var listsToCheck = new List<object>();

            object singleCol = Json.Obj(contents, "singleColumnBrowseResultsRenderer");
            if (singleCol != null)
            {
                var tabsIndices = Json.Arr(singleCol, "tabs");
                if (tabsIndices != null && tabsIndices.Count > 0)
                {
                    object tab = Json.Obj(tabsIndices[0], "tabRenderer");
                    object secList = Json.Obj(Json.Obj(tab, "content"), "sectionListRenderer");
                    if (secList != null) listsToCheck.Add(secList);
                }
            }
            object twoCol = Json.Obj(contents, "twoColumnBrowseResultsRenderer");
            if (twoCol != null)
            {
                var tabsIndices = Json.Arr(twoCol, "tabs");
                if (tabsIndices != null && tabsIndices.Count > 0)
                {
                    object tab = Json.Obj(tabsIndices[0], "tabRenderer");
                    object secList = Json.Obj(Json.Obj(tab, "content"), "sectionListRenderer");
                    if (secList != null) listsToCheck.Add(secList);
                }
                var secondary = Json.Obj(twoCol, "secondaryContents");
                var secList2 = Json.Obj(secondary, "sectionListRenderer");
                if (secList2 != null) listsToCheck.Add(secList2);
            }
            if (listsToCheck.Count == 0)
            {
                object md = Json.Obj(contents, "musicBrowseRenderer") ?? Json.Obj(contents, "musicAndPodcastHomeListRenderer");
                if (md != null) listsToCheck.Add(md);
            }

            foreach (object sectionListObj in listsToCheck)
            {
                var sections = Json.Arr(sectionListObj, "contents");
                if (sections == null) continue;
                foreach (object sec in sections)
                {
                    object carousel = Json.Obj(sec, "musicCarouselShelfRenderer") ?? Json.Obj(sec, "gridRenderer") ?? Json.Obj(sec, "musicCardShelfRenderer");
                    if (carousel != null)
                    {
                        string title = "";
                        object header = Json.Obj(carousel, "header");
                        object basicHeader = Json.Obj(header, "musicCarouselShelfBasicHeaderRenderer");
                        var titleRuns = Json.Arr(Json.Obj(basicHeader, "title"), "runs");
                        if (titleRuns != null && titleRuns.Count > 0) title = Json.Str(titleRuns[0], "text");
                        if (string.IsNullOrEmpty(title)) title = Json.Str(Json.Obj(basicHeader, "title"), "simpleText");
                        if (string.IsNullOrEmpty(title)) title = "Featured Music";

                        var shelf = new Shelf { Title = title };
                        var arr = Json.Arr(carousel, "contents");
                        if (arr != null)
                        {
                            foreach (object o in arr)
                            {
                                var item = ParseMusicItem(o);
                                if (item != null) shelf.Items.Add(item);
                            }
                        }
                        if (shelf.Items.Count > 0) page.Shelves.Add(shelf);
                        continue;
                    }

                    object shelfRenderer = Json.Obj(sec, "musicShelfRenderer");
                    if (shelfRenderer != null)
                    {
                        string title = Json.Str(Json.Obj(Json.Obj(shelfRenderer, "title"), "runs"), "text");
                        var shelf = new Shelf { Title = string.IsNullOrEmpty(title) ? "Music" : title };
                        var arr = Json.Arr(shelfRenderer, "contents");
                        if (arr != null) foreach (object o in arr) { var item = ParseMusicItem(o); if (item != null) shelf.Items.Add(item); }
                        if (shelf.Items.Count > 0) page.Shelves.Add(shelf);
                        continue;
                    }

                    object playlistShelf = Json.Obj(sec, "musicPlaylistShelfRenderer");
                    if (playlistShelf != null)
                    {
                        var arr = Json.Arr(playlistShelf, "contents");
                        if (arr != null)
                        {
                            foreach (object o in arr)
                            {
                                var item = ParseMusicItem(o);
                                if (item != null) page.Items.Add(item);
                            }
                        }
                        continue;
                    }

                    object itemSection = Json.Obj(sec, "itemSectionRenderer");
                    if (itemSection != null)
                    {
                        var itemsArr = Json.Arr(itemSection, "contents");
                        if (itemsArr != null)
                        {
                            foreach (object o in itemsArr)
                            {
                                var item = ParseMusicItem(o);
                                if (item != null) page.Items.Add(item);
                            }
                        }
                        continue;
                    }

                    object directItem = Json.Obj(sec, "musicResponsiveListItemRenderer") ?? Json.Obj(sec, "musicTwoRowItemRenderer");
                    if (directItem != null)
                    {
                        var item = ParseMusicItem(sec);
                        if (item != null) page.Items.Add(item);
                        continue;
                    }

                    var nestedItems = CollectNestedItems(sec);
                    if (nestedItems != null && nestedItems.Count > 0)
                    {
                        page.Items.AddRange(nestedItems);
                    }
                }
            }
            return page;
        }

        `;

s = s.substring(0, start) + newCode + s.substring(end);
fs.writeFileSync(path, s, 'utf8');
console.log('Fixed ParseMusicBrowse with secondaryContents and musicPlaylistShelfRenderer');
