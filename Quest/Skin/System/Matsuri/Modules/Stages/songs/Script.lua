local ui = require("harbor")
local scores = require("localscores")
local names = {"Easy", "Normal", "Hard", "Extreme", "Extra"}
local list, node, difficulty, errorText
local levels = {}
local mode, row, start, speed = "songs", 1, 0, 100
local preview, remaining, duration
local lastMove, steps = 0, 0
local sleeves, delay = {}, nil
local visible, first, rowY, rowHeight = 6, 0, 192, 76

local function clearCovers()
    for _, sleeve in pairs(sleeves) do
        if sleeve.image then sleeve.image:Dispose() end
    end
    sleeves = {}
end

local function closePreview()
    if preview then
        preview:Stop()
        preview:Dispose()
        preview = nil
    end
end

local function listen()
    -- The sound API seeks in playback milliseconds, while the slider
    -- always refers to the original song, independent of tempo.
    preview:Stop()
    preview:SetSpeed(speed / 100)
    preview:Play()
    preview:SetTimestampMs(start * 100000 / speed)
    remaining = 2.5
end

local function launch(practice)
    local id, source = levels[difficulty].id, levels[difficulty].source
    local mounted
    if practice then
        mounted = source:MountPractice(id, start * 1000, speed)
    else
        mounted = source:MountIfNotLocked(id)
    end
    if not mounted then
        errorText = source.IsLocked and "Locked" or "Chart unavailable"
        return
    end
    closePreview()
    ui.sound("Decide")
    return Exit("play")
end

local function practiceOptions(x,y)
    if ui.cancel() or (x and math.abs(x-400)<140 and math.abs(y-597)<33) then
        ui.sound("Cancel")
        closePreview()
        mode, row, errorText = "songs", 4, nil
        return
    end
    row = ui.move(row, ui.axis(false), 3)
    if not preview.Loaded then
        remaining = remaining + fps.deltaTime
        if remaining > 5 then errorText = "Audio unavailable" end
        return
    end
    errorText = nil
    if not duration then
        duration = math.floor(preview.DurationMs / 1000)
        if duration > 0 then
            start = math.min(start, duration-1)
            listen()
        end
    end
    if duration <= 0 then errorText = "Audio unavailable"; return end
    remaining = remaining - fps.deltaTime
    if remaining <= 0 and preview.IsPlaying then preview:Stop() end
    local delta = ui.axis(true)
    if x and math.abs(x-400) <= 307 then
        if math.abs(y-346) <= 25 then
            row, start = 1, math.max(0,math.min(duration-1,math.floor((x-113)/574*duration+.5)))
            return listen()
        elseif math.abs(y-522) <= 37 then return launch(true)
        elseif math.abs(y-283) <= 37 then row = 1
        elseif math.abs(y-433) <= 37 then row = 2
        else return end
        if x >= 488 then delta = x < 581 and -1 or 1 end
    end
    if delta ~= 0 and row < 3 then
        if row == 1 then
            steps = fps.ms-lastMove < 350 and steps + 1 or 1
            lastMove = fps.ms
            start = math.max(0, math.min(duration-1, start + delta*(steps > 4 and 5 or 1)))
        else
            speed = math.max(50, math.min(150, speed + delta*5))
        end
        listen()
    elseif ui.confirm() then
        if row == 3 then return launch(true) end
        row = row + 1
        ui.sound("Move")
    end
end

local function time(seconds)
    return string.format("%d:%02d", math.floor(seconds/60), seconds%60)
end

local function drawPractice()
    ui.sprite("Panel", 400, 360, 800, 720)
    ui.text(node.SongTitle, 400, 151, 36, ui.white, 635)
    ui.text("Practice", 400, 211, 29, ui.gold)
    ui.row(400, 283, 614, "Start", row == 1, "<   "..time(start).."   >")
    local bar = ui.image("Light")
    bar:SetScale(574/64, 9/64)
    bar:SetColor(ui.blue)
    bar:Draw(113, 342)
    if duration and duration > 0 then
        local width = 574*start/duration
        bar:SetColor(ui.gold)
        bar:SetScale((width+1)/64,9/64)
        bar:Draw(113,342)
        ui.sprite("Light",113+width,346,10,23)
        ui.text(time(duration),671,383,21,ui.white)
    end
    ui.row(400, 433, 614, "Playback speed", row == 2, "<   "..speed.."%   >")
    ui.row(400, 522, 614, "Start practice", row == 3)
    ui.text(errorText or "B   Back", 400, 597, 24, ui.white)
end

local keyboard = require("songsearch")
local levelMenu = require("levels")
local tabs = {"Library", "Favorites", "Recent", "Level", "Search"}
local tabX = {196, 444, 682, 888, 1100}
local tabWidth = {222, 254, 208, 184, 218}
local defaults = {course=-1,rating=-1,order=0}
local filter = defaults
local function filtered()
    return filter.course>=0 or filter.rating>=0 or filter.order~=0
end
local query, search, focus, savedCursor = "", nil, 1, 0
local tab, collection, cursor = 1, nil, 0
local count, index, path, favorite = 0, 0, "", false
local lastScroll, coverDelay, samples

-- One bookmark per library folder. Keep chart IDs across rescans and use
-- the last index only as a fallback for charts removed from the library.
local bookmarks, dirty = {}, false
local file = "positions.tsv"
for folder, slot, offset, id in (STORAGE and STORAGE:ReadText(file) or ""):gmatch("([^\t\r\n]+)\t(%d+)\t(%d+)\t([^\t\r\n]+)") do
    bookmarks[folder] = {slot=tonumber(slot), offset=math.min(visible-1,tonumber(offset)), id=id}
end

local function key(item)
    local id = item.UniqueId
    if not id or id == "" then id = item.SongTitle or item.Title or "" end
    return (item.IsFolder and "f:" or "s:") .. id:gsub("[%%/\t\r\n]", function(c)
        return string.format("%%%02x", string.byte(c))
    end)
end

local function folderKey(item)
    local path = ""
    while item and not item.IsRoot do
        path = "/"..key(item)..path
        item = item.Parent
    end
    return path
end

local function saveBookmarks()
    if not dirty or not STORAGE then return end
    local lines = {}
    for folder, mark in pairs(bookmarks) do
        lines[#lines+1] = table.concat({folder,mark.slot,mark.offset,mark.id},"\t")
    end
    dirty = not STORAGE:WriteText(file, table.concat(lines,"\n"))
end

local function restoreFolder(folder)
    local mark = bookmarks[folder]
    if not mark or list.PageCount == 0 then return end
    local slot, current = math.min(mark.slot, list.PageCount-1), list.PageIndex
    if key(list:GetSongNodeAtOffset(slot-current)) ~= mark.id then
        for i=0,list.PageCount-1 do
            if key(list:GetSongNodeAtOffset(i-current)) == mark.id then slot = i; break end
        end
    end
    list:Move(slot-current)
end

local function browsingResults()
    return query~="" or filtered()
end

local function chartLabel(source,d)
    local name = source.ChartName
    return name and name~="" and name or names[d+1]
end

local function sortedLabel(i)
    if filter.order==0 then return end
    local item = search:ChartAt(i)
    return chartLabel(item.Source,item.Course).."   Lv. "..item.Chart.Level
end

local function at(offset)
    if count == 0 then return end
    if collection then return collection[(cursor + offset) % count] end
    return list:GetSongNodeAtOffset(offset)
end

-- The list and the detail view share one copy of each visible cover.
local function loadCovers()
    local old = sleeves
    sleeves = {}
    for i=first,math.min(first+visible,count)-1 do
        local item = at(i-index)
        local sleeve = old[i]
        if sleeve and sleeve.item == item then
            old[i] = nil
        else
            sleeve = {item=item, title=item.SongTitle, folder=item.IsFolder, chart=sortedLabel(i)}
            if item.IsFolder then sleeve.total = item.RecursiveVisibleSongCount end
        end
        if not coverDelay and not sleeve.requested and item.HasPreimage then
            sleeve.image, sleeve.requested = item:GetPreimage(), true
        end
        sleeves[i] = sleeve
    end
    for _, sleeve in pairs(old) do
        if sleeve.image then sleeve.image:Dispose() end
    end
end

local function selectSong(moving)
    closePreview()
    if not moving then clearCovers() end
    delay, row, coverDelay = .24, 1, nil
    start, speed = 0, 100
    count = collection and collection.Count or list.PageCount
    cursor = math.max(0, math.min(cursor, count-1))
    index = collection and cursor or list.PageIndex
    if not moving then first = 0 end
    if index < first then first = index
    elseif index >= first+visible then first = index-visible+1 end
    node = at(0)
    levels, difficulty, errorText = {}, 1, nil
    favorite = node and node.IsFavorite
    path = ""
    if not node then row = 0; return end
    local parent = node.Parent
    if tab == 1 and not browsingResults() and parent and not parent.IsRoot then
        local folder, id = folderKey(parent), key(node)
        local mark = bookmarks[folder]
        if not moving and mark and mark.id == id then
            first = math.max(0,math.min(index-mark.offset,count-visible))
        end
        if not mark or mark.slot ~= index or mark.id ~= id or mark.offset ~= index-first then
            bookmarks[folder], dirty = {slot=index, offset=index-first, id=id}, true
        end
    end
    while parent and not parent.IsRoot do
        path = parent.Title .. (path == "" and "" or "  /  "..path)
        parent = parent.Parent
    end
    if node.IsFolder then
        samples = {}
        for i=0,node.ChildrenCount-1 do
            local child = node:Child(i)
            if child.IsSong and child.HiddenIndex == 0 or child.IsFolder and child.RecursiveVisibleSongCount > 0 then
                samples[#samples+1] = child.SongTitle
                if #samples == 4 then break end
            end
        end
    elseif node.IsSong then
        if filter.order~=0 then
            local item = search:ChartAt(index)
            local chart = item.Chart
            levels[1] = {id=item.Course,source=item.Source,label=chartLabel(item.Source,item.Course),
                         level=chart.Level,bpm=chart.BPM}
            return
        end
        for i=0,node.VariantCount-1 do
            local source = node:Variant(i)
            for d=0,4 do
                local chart = source:GetChart(d)
                if chart and (not browsingResults() or search:Matches(source,d)) then
                    local label = chartLabel(source,d)
                    levels[#levels+1] = {id=d, source=source, label=label, level=chart.Level, bpm=chart.BPM}
                end
            end
        end
        table.sort(levels, function(a,b)
            if a.level ~= b.level then return a.level < b.level end
            if a.id ~= b.id then return a.id < b.id end
            return a.label < b.label
        end)
    end
end

local function openTab(nextTab)
    if nextTab ~= tab then cursor = 0
    elseif browsingResults() then cursor = savedCursor end
    query, search, focus, filter = "", nil, nextTab, defaults
    tab, collection = nextTab, nil
    if tab == 2 then collection = list:GetFavorites()
    elseif tab == 3 then collection = list:GetRecentlyPlayed() end
    selectSong()
end

local function beginSearch(levelsOnly)
    saveBookmarks()
    closePreview()
    if not search then
        savedCursor = cursor
        search = list:CreateSearch(collection)
    end
    if levelsOnly then
        levelMenu.open(search,query,filter)
        mode = "levels"
    else
        keyboard.open(search,query,browsingResults() and cursor or 0,sortedLabel)
        mode = "search"
    end
end

local function clearSearch()
    if query=="" or not filtered() then return openTab(tab) end
    query,cursor,collection = "",0,search:Find("")
    selectSong()
end

local function editLevels(x,y)
    local action,choice,jump = levelMenu.update(x,y)
    if not action then return end
    levelMenu.close()
    mode,focus = "songs",tab
    if action=="back" then
        if not browsingResults() then search=nil end
        row,delay = node and 1 or 0,.24
        ui.sound("Cancel")
        return
    end
    ui.sound("Decide")
    if query=="" and choice.course<0 and choice.rating<0 and choice.order==0 then
        return openTab(tab)
    end
    filter = choice
    search:SetFilter(filter.course,filter.rating,filter.order)
    collection = search:Find(query)
    cursor = jump and search:FirstAtLevel(jump) or 0
    selectSong()
    if jump then first = math.max(0,math.min(index,count-visible)) end
    if not node then focus = 4 end
end

local function editSearch(x,y)
    local action, text, matches, selected = keyboard.update(x,y)
    if not action then return end
    keyboard.close()
    mode, focus = "songs",tab
    ui.sound(action=="cancel" and "Cancel" or "Decide")
    if action=="clear" and query~="" then
        clearSearch()
    elseif action=="apply" then
        query, collection, cursor = text, matches, selected
        selectSong()
    else
        -- Typing changes the matching difficulty mask, even when we cancel.
        if browsingResults() then search:Find(query) else search = nil end
        row, delay = node and 1 or 0, .24
    end
end

local function refresh()
    local settings = GenerateSongListSettings()
    settings.GroupBySong = true
    settings.AppendMainRandomBox, settings.AppendSubRandomBoxes = false, false
    settings.SubBackBoxFrequency, settings.FlattenOpenedFolders = 0, false
    settings.ModuloPagination, settings.ModuloMovement = true, true
    settings.MandatoryDifficultyMatchAll = false
    settings:SetMandatoryDifficultyList({0,1,2,3,4})
    list = RequestSongList(settings)
    openTab(tab)
end

function activate()
    ui.load()
    for _,entry in ipairs(levels) do entry.best = nil end
    mode, row, delay = "songs", 1, .24
    if IsSongsEnumDone() then
        if not list then refresh()
        elseif browsingResults() then
            favorite = node and node.IsFavorite
        elseif collection then
            local previous, level = node and node.UniqueId, difficulty
            openTab(tab)
            if node and node.UniqueId == previous then difficulty = math.min(#levels, level) end
        end
    end
end

function deactivate()
    saveBookmarks()
    closePreview()
    clearCovers()
end

function afterSongEnum()
    deactivate()
    keyboard.close()
    levelMenu.close()
    query, search, filter = "",nil,defaults
    mode, list, node, collection, count = "songs", nil, nil, nil, 0
end

-- Wait for the selection to settle before opening a file. Keep only the
-- visible jackets alive, even when scrolling through a large library.
local function browsePreview()
    if delay then
        delay = delay - fps.deltaTime
        if delay > 0 then return end
        delay = nil
        saveBookmarks()
        if #levels == 0 or node.IsLocked then return end
        local choice = levels[difficulty]
        local path = choice.source:GetChart(choice.id).AudioPath
        if not path or path == "" then return end
        preview = SOUND:CreatePreviewFromAbsolutePath(path)
        remaining = nil
    end
    if not preview or not preview.Loaded then return end
    if not remaining then
        if preview.DurationMs <= 0 then closePreview(); return end
        local offset = levels[difficulty].source.DemoStart or 0
        preview:SetVolumePercent(65)
        preview:Play()
        preview:SetTimestampMs(offset >= 0 and offset < preview.DurationMs and offset or 0)
        remaining = 12
    else
        remaining = remaining - fps.deltaTime
        if remaining <= 0 then closePreview() end
    end
end

local function toggleFavorite()
    if not node:ToggleFavorite() then errorText = "Could not save favorite"; return end
    favorite, errorText = node.IsFavorite, nil
    ui.sound(favorite and "Decide" or "Cancel")
    if tab == 2 then
        if not browsingResults() then openTab(2)
        else
            -- A level-sorted favorite can have several rows for the same song.
            search:Remove(node)
            collection = search:Find(query)
            selectSong()
        end
    end
end

local function moveSong(delta)
    if count < 2 or delta == 0 then return end
    if collection then cursor = (cursor+delta) % count else list:Move(delta) end
    if math.abs(delta)==visible then first=math.max(0,math.min(count-visible,first+delta)) end
    selectSong(true)
    if lastScroll and fps.ms-lastScroll < 155 then
        coverDelay = .16
    else
        ui.sound("Move")
    end
    lastScroll = fps.ms
end

local function chartPage()
    return math.floor((difficulty-1)/5)*5+1
end

local function choose(i)
    row = 2
    if difficulty == i then return end
    difficulty, errorText = i, nil
    ui.sound("Move")
    closePreview()
    delay, start = .24, 0
end

local function pick(x,y)
    if math.abs(y-64) <= 44 then
        for i=1,#tabs do
            if math.abs(x-tabX[i]) <= tabWidth[i]/2 then
                ui.sound("Move")
                if i>=4 then beginSearch(i==4) else openTab(i) end
                return
            end
        end
    end
    if browsingResults() and x>=84 and x<=641 and math.abs(y-129)<25 then
        if x>=518 then clearSearch() else beginSearch(query=="") end
        return
    end
    if not node then return end
    if x >= 84 and x <= 641 then
        local slot = math.floor((y-rowY+rowHeight/2)/rowHeight)
        if tab == 1 and path ~= "" and math.abs(y-129)<25 then
            if list:CloseFolder() then ui.sound("Cancel"); selectSong() end
        elseif slot >= 0 and slot < visible and first+slot < count then
            row = 1
            if first+slot ~= index then moveSong(first+slot-index) end
            return node.IsFolder
        elseif count > visible and math.abs(y-647)<35 then
            if x < 234 then moveSong(math.max(-visible,-index))
            elseif x > 491 then moveSong(math.min(visible,count-1-index)) end
        end
    elseif x >= 677 and x <= 1196 then
        if node.IsFolder then
            if math.abs(y-625)<=45 then row = 1; return true end
        elseif #levels > 0 then
            if math.abs(y-625)<=45 then row = x<837 and 3 or x<1037 and 4 or 6; return true end
            if x>=1104 and y>=119 and y<218 then row = 5; return true end
            if #levels>5 and math.abs(y-257)<26 and x>1030 then
                local page=(math.floor((difficulty-1)/5)+(x<1113 and -1 or 1))%math.ceil(#levels/5)
                choose(page*5+1)
            elseif y>=283 and y<563 then
                local i=chartPage()+math.floor((y-283)/56)
                if levels[i] then choose(i) end
            end
        end
    end
end

function update()
    local pixel = INPUT:CabinetClick()-1
    local x,y
    if pixel >= 0 then x,y = pixel%1280,math.floor(pixel/1280) end
    if mode == "scores" then
        if scores.update(x,y) then mode = "songs" end
        return
    end
    if mode == "practice" then return practiceOptions(x,y) end
    if mode == "search" then return editSearch(x,y) end
    if mode == "levels" then return editLevels(x,y) end
    if ui.cancel() then
        ui.sound("Cancel")
        if browsingResults() then clearSearch()
        elseif list and tab ~= 1 then openTab(1)
        elseif list and list:CloseFolder() then selectSong()
        else
            deactivate()
            return Exit("title")
        end
        return
    end
    if not IsSongsEnumDone() then return end
    if not list then refresh() end
    local dx, dy, confirm = ui.axis(true), ui.axis(false), ui.confirm()
    if x then
        confirm = pick(x,y)
        if mode~="songs" then return end
    elseif row == 0 then
        if dx ~= 0 then
            focus = ui.move(focus,dx,#tabs)
        elseif confirm and focus>=4 then return beginSearch(focus==4)
        elseif confirm or dy > 0 then
            if focus<4 and focus~=tab then openTab(focus) end
            focus = tab
            if node then row = 1; ui.sound("Decide") end
        end
        confirm = false
    elseif row == 1 then
        if dy ~= 0 then moveSong(dy)
        elseif dx < 0 then row,focus = 0,tab
        elseif dx > 0 and #levels > 0 then row = 2 end
    elseif row == 2 then
        if dx < 0 then row = 1
        elseif dy < 0 and difficulty == 1 then row = 5
        elseif dy > 0 and difficulty == #levels then row = 3
        elseif dy ~= 0 then choose(difficulty+dy) end
    elseif row == 5 then
        if dx < 0 then row = 1
        elseif dy ~= 0 then row = dy > 0 and 2 or 0 end
    elseif dy < 0 then row = 2
    elseif dx < 0 then row = row == 6 and 4 or row == 4 and 3 or 1
    elseif dx > 0 then row = row == 3 and 4 or 6 end
    if node and confirm then
        if node.IsFolder and list:OpenFolder() then
            restoreFolder(folderKey(node))
            ui.sound("Decide")
            selectSong()
        elseif #levels == 0 then
            errorText = "Chart unavailable"
        elseif row == 5 then
            toggleFavorite()
        elseif row == 6 then
            closePreview()
            mode = "scores"
            scores.open(levels[difficulty])
            return
        elseif levels[difficulty].source.IsLocked then
            errorText = "Locked"
        elseif row < 3 then
            row = 3
            ui.sound("Decide")
        elseif row == 3 then
            return launch(false)
        else
            local choice = levels[difficulty]
            local audio = choice.source:GetChart(choice.id).AudioPath
            if not audio or audio == "" then errorText = "Audio unavailable"; return end
            closePreview()
            mode, row, duration, remaining = "practice", 1, nil, 0
            preview = SOUND:CreatePreviewFromAbsolutePath(audio)
            return
        end
    end
    if node then
        if row == 1 and count > 1 then INPUT:EnableSongScroll() end
        if coverDelay then
            coverDelay = coverDelay - fps.deltaTime
            if coverDelay <= 0 then coverDelay = nil; loadCovers() end
        end
        if not sleeves[index] or sleeves[index].item ~= node or not sleeves[first] then loadCovers() end
        browsePreview()
    end
end

local function rect(x,y,w,h,color)
    ui.image("Light"):SetColor(color)
    ui.sprite("Light",x,y,w,h)
end

local function cover(sleeve,x,y,size)
    local image = sleeve.image
    if sleeve.folder then
        ui.sprite("Crate",x,y,size,size*.84)
    elseif image and image.Loaded then
        local side = math.min(image.Width, image.Height)
        image:SetScale(size/side,size/side)
        image:DrawRectAtAnchor(x,y,math.floor((image.Width-side)/2),math.floor((image.Height-side)/2),side,side,"center")
    else
        ui.sprite("Record",x,y,size,size)
    end
end

local function action(x,width,label,active)
    ui.sprite(active and "Focus" or "Row",x,625,width,86)
    ui.text(label,x,632,26,ui.white,width+24)
end

local function drawScope()
    if browsingResults() then
        local parts = {}
        if query~="" then parts[#parts+1] = query end
        if filter.course>=0 then parts[#parts+1] = names[filter.course+1] end
        if filter.rating>=0 then parts[#parts+1] = "Lv. "..filter.rating end
        if filter.order~=0 then parts[#parts+1] = filter.order==1 and "Low first" or "High first" end
        ui.text(table.concat(parts,"   "),96,138,21,ui.gold,414,"left")
        ui.text("Clear",578,138,21,ui.blue)
    elseif path ~= "" then ui.text((tab==1 and "<  " or "")..path,96,131,22,ui.blue,530,"left") end
end

local function drawList()
    for i=first,math.min(first+visible,count)-1 do
        local sleeve = sleeves[i]
        if sleeve then
            local selected = i==index
            local y = rowY+(i-first)*rowHeight
            if selected then
                local settle = lastScroll and math.max(0,1-(fps.ms-lastScroll)/120) or 0
                rect(362,y,555,70,ui.white)
                rect(88+4*settle,y,8+8*settle,70,row==1 and ui.gold or ui.blue)
            end
            cover(sleeve,131,y,54)
            local subtitle = sleeve.folder and (sleeve.total..(sleeve.total==1 and " song" or " songs")) or sleeve.chart or sleeve.item.Subtitle
            if subtitle and subtitle~="" then
                ui.text(subtitle,178,y+29,17,selected and ui.ink or ui.blue,409,"left")
            end
            ui.text(sleeve.title,178,y+((subtitle and subtitle~="") and -3 or 11),26,
                    selected and ui.ink or ui.white,411,"left")
            if sleeve.folder then ui.text(">",610,y+5,26,selected and ui.ink or ui.gold) end
        end
    end
    if count>visible then
        ui.sprite("Row",159,647,150,62)
        ui.sprite("Row",566,647,150,62)
        ui.text("<",159,651,32,index>0 and ui.white or ui.ink)
        ui.text(">",566,651,32,index<count-1 and ui.white or ui.ink)
    end
    ui.text((index+1).." / "..count,362,652,24,ui.blue)
end

local titleFont
local function detailTitle(sleeve)
    if not titleFont then titleFont = TEXT:CreateGlyphCached(28) end
    if not sleeve.lines then
        sleeve.lines = titleFont:WrapToLines(sleeve.title,254,1)
        sleeve.size = 28
        if sleeve.lines.Length > 2 then
            sleeve.lines = titleFont:WrapToLines(sleeve.title,254,23/28)
            sleeve.size = 23
        end
    end
    local lines = sleeve.lines
    local n = math.min(3,lines.Length)
    for i=0,n-1 do
        local value = lines[i]..(i==2 and lines.Length>3 and "…" or "")
        ui.text(value,846,161+30*i,sleeve.size,ui.white,254,"left")
    end
    return 170+n*30
end

local function drawDetails()
    local current = sleeves[index]
    if not current then return end
    cover(current,754,193,142)
    local chart = levels[difficulty]
    if current.folder then
        ui.text(node.SongTitle,846,180,32,ui.white,336,"left")
        ui.text(current.total..(current.total==1 and " song" or " songs"),846,226,24,ui.blue,330,"left")
        for i,title in ipairs(samples) do
            ui.text(title,694,279+i*56,26,ui.white,482,"left")
        end
        action(937,510,"Open",row==1)
    elseif chart then
        local bpmY=detailTitle(current)
        if chart.bpm and chart.bpm>0 then
            ui.text(math.floor(chart.bpm+.5).." BPM",846,bpmY,22,ui.blue,199,"left")
        end
        ui.sprite(row==5 and "Focus" or "Row",1150,165,82,82)
        ui.image("Heart"):SetColor(favorite and (row==5 and ui.white or ui.coral) or ui.blue)
        ui.sprite("Heart",1150,165,40,40)
        local from = chartPage()
        if #levels>5 then
            for _,x in ipairs({1070,1153}) do
                ui.sprite("Row",x,255,75,44)
                ui.text(x<1113 and "<" or ">",x,258,25,ui.white)
            end
        end
        local colors = {ui.blue,ui.gold,ui.coral,ui.white,ui.blue}
        for i=from,math.min(from+4,#levels) do
            local entry, y = levels[i],311+(i-from)*56
            local color, selected = colors[entry.id+1], i==difficulty
            if selected and row==2 then rect(937,y,518,56,ui.white) end
            if selected then rect(937,y,510,48,color)
            else
                ui.sprite("Row",937,y,510,48)
                rect(686,y,8,48,color)
            end
            if entry.best == nil then
                local best = entry.source:GetChart(entry.id):GetPlayerBestScore(0)
                entry.best = best.HasBeenPlayed and best.HighScore or false
            end
            ui.text(entry.label,687,y+5,25,selected and ui.ink or ui.white,entry.best and 178 or 340,"left")
            if entry.best then ui.text(entry.best,1061,y+5,22,selected and ui.ink or ui.white,163,"right") end
            ui.text("Lv. "..entry.level,1168,y+5,24,selected and ui.ink or color,110,"right")
        end
        action(757,150,"Play",row==3)
        action(937,192,"Practice",row==4)
        action(1117,150,"Scores",row==6)
    end
    if errorText then ui.text(errorText,935,571,21,ui.gold,495) end
end

function draw()
    ui.backdrop()
    if mode == "scores" then return scores.draw(node.SongTitle,levels[difficulty]) end
    if mode == "practice" then return drawPractice() end
    if mode == "search" then return keyboard.draw() end
    if mode == "levels" then return levelMenu.draw() end
    ui.sprite("Panel",640,360,1176,692)
    for i,title in ipairs(tabs) do
        local x,w = tabX[i],tabWidth[i]
        if row==0 and i==focus then ui.sprite("Focus",x,64,w,76) end
        if i==tab or (i==4 and filtered()) or (i==5 and query~="") then rect(x,97,w-22,6,ui.gold) end
        ui.text(title,x,75,28,(i==tab or (row==0 and i==focus)) and ui.white or ui.blue,w+10)
    end
    drawScope()
    if not list or not node then
        local empty = {"No songs found", "No favorites yet", "No recent songs"}
        ui.sprite("Record",640,303,234,234)
        ui.text(list and (browsingResults() and "No matching songs" or empty[tab]) or "Scanning songs…",640,492,36)
        return
    end
    drawList()
    drawDetails()
end
