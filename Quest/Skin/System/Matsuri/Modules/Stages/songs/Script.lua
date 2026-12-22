local ui = require("harbor")
local names = {"Easy", "Normal", "Hard", "Extreme", "Extra"}
local list, node, difficulty, errorText
local levels = {}
local mode, row, start, speed = "songs", 1, 0, 100
local preview, remaining, duration
local lastMove, steps = 0, 0
local sleeves, delay, slide = {}, nil, 0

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

local tabs = {"Library", "Favorites", "Recent"}
local tab, collection, cursor = 1, nil, 0
local count, index, path, favorite = 0, 0, "", false

local function at(offset)
    if count == 0 then return end
    if collection then return collection[(cursor + offset) % count] end
    return list:GetSongNodeAtOffset(offset)
end

local function loadCovers()
    clearCovers()
    for offset=-1,1 do
        if offset == 0 or count > 1 then
            local item = at(offset)
            if item then
                local sleeve = {title=item.SongTitle, folder=item.IsFolder}
                if item.IsFolder then
                    sleeve.total = item.RecursiveVisibleSongCount
                    sleeve.sample = {}
                    if offset == 0 then
                        for i=0,item.ChildrenCount-1 do
                            local child = item:Child(i)
                            if child.IsSong and child.HiddenIndex == 0 or
                               child.IsFolder and child.RecursiveVisibleSongCount > 0 then
                                table.insert(sleeve.sample, child.SongTitle)
                                if #sleeve.sample == 3 then break end
                            end
                        end
                    end
                elseif item.HasPreimage then
                    sleeve.image = item:GetPreimage()
                end
                sleeves[offset] = sleeve
            end
        end
    end
end

local function selectSong()
    closePreview()
    clearCovers()
    delay, row = .24, 1
    start, speed = 0, 100
    count = collection and collection.Count or list.PageCount
    cursor = math.max(0, math.min(cursor, count-1))
    index = collection and cursor or list.PageIndex
    node = at(0)
    levels, difficulty, errorText = {}, 1, nil
    favorite = node and node.IsFavorite
    path = ""
    if not node then row = 0; return end
    local parent = node.Parent
    while parent and not parent.IsRoot do
        path = parent.Title .. (path == "" and "" or "  /  "..path)
        parent = parent.Parent
    end
    if node.IsSong then
        for i=0,node.VariantCount-1 do
            local source = node:Variant(i)
            for d=0,4 do
                local chart = source:GetChart(d)
                if chart then
                    local label = source.ChartName
                    if not label or label == "" then label = names[d+1] end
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
    if nextTab ~= tab then cursor = 0 end
    tab, collection, slide = nextTab, nil, 0
    if tab == 2 then collection = list:GetFavorites()
    elseif tab == 3 then collection = list:GetRecentlyPlayed() end
    selectSong()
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
    mode, row, delay = "songs", 1, .24
    if IsSongsEnumDone() then
        if not list then refresh()
        elseif collection then
            local previous, level = node and node.UniqueId, difficulty
            openTab(tab)
            if node and node.UniqueId == previous then difficulty = math.min(#levels, level) end
        end
    end
end

function deactivate()
    closePreview()
    clearCovers()
end

function afterSongEnum()
    deactivate()
    mode, list, node, collection, count = "songs", nil, nil, nil, 0
end

-- Wait for the selection to settle before opening a file. Keep only the
-- visible jackets alive, even when scrolling through a large library.
local function browsePreview()
    if delay then
        delay = delay - fps.deltaTime
        if delay > 0 then return end
        delay = nil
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
    if tab == 2 then openTab(2) end
end

-- Drawing and picking share the same layout, including the last partial page.
local function slots()
    local first = math.floor((difficulty-1)/5)*5+1
    local n = math.min(5,#levels-first+1)
    local step = 1008 / math.max(3,n)
    return first,n,step,640-(n-1)*step/2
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
            if math.abs(x-(640+(i-2)*338)) <= 164 then
                ui.sound("Move")
                openTab(i)
                return
            end
        end
    end
    if not node then return end
    if tab == 1 and path ~= "" and x >= 90 and x <= 475 and math.abs(y-143) <= 31 then
        if list:CloseFolder() then ui.sound("Cancel"); selectSong() end
    elseif y >= 172 and y <= 402 then
        row = 1
        if count > 1 and x >= 72 and x <= 434 then return -1 end
        if count > 1 and x >= 846 and x <= 1208 then return 1 end
        if math.abs(x-640) <= 178 then return 0,true end
    elseif math.abs(y-521) <= 45 and #levels > 0 then
        local first,n,step,left = slots()
        if #levels > 5 and math.abs(x-640) > 504 and math.abs(x-640) < 586 then
            local page = (math.floor((first-1)/5)+(x<640 and -1 or 1))%math.ceil(#levels/5)
            choose(page*5+1)
        else
            for i=0,n-1 do
                if math.abs(x-left-i*step) <= step/2 then choose(first+i); break end
            end
        end
    elseif math.abs(y-629) <= 43 then
        if node.IsFolder and math.abs(x-640) <= 152 then row = 1; return 0,true end
        if #levels == 0 then return end
        for i=3,5 do
            if math.abs(x-(640+(i-4)*324)) <= 152 then row = i; return 0,true end
        end
    end
end

function update()
    local pixel = INPUT:CabinetClick()-1
    local x,y
    if pixel >= 0 then x,y = pixel%1280,math.floor(pixel/1280) end
    if mode == "practice" then return practiceOptions(x,y) end
    if ui.cancel() then
        ui.sound("Cancel")
        if list and tab ~= 1 then openTab(1)
        elseif list and list:CloseFolder() then selectSong()
        else
            deactivate()
            return Exit("title")
        end
        return
    end
    if not IsSongsEnumDone() then return end
    if not list then refresh() end
    slide = slide > 0 and math.max(0,slide-fps.deltaTime*5) or math.min(0,slide+fps.deltaTime*5)
    local dx, dy, confirm = ui.axis(true), ui.axis(false), ui.confirm()
    if x then
        dx,confirm = pick(x,y)
        dx,dy = dx or 0,0
    end
    -- Up from the jackets reaches the tabs. Empty tabs stay navigable.
    if dy ~= 0 and node then
        row = ui.move(row+1, dy, node.IsFolder and 2 or 6)-1
    end
    if row == 0 then
        if dx ~= 0 then openTab(ui.move(tab, dx, #tabs)); row = 0
        elseif confirm and node then row = 1; ui.sound("Decide") end
    elseif row == 1 and dx ~= 0 and count > 1 then
        if collection then cursor = (cursor+dx) % count else list:Move(dx) end
        selectSong()
        slide = dx
        ui.sound("Move")
    elseif row == 2 and dx ~= 0 and #levels > 1 then
        choose((difficulty-1+dx)%#levels+1)
    elseif row >= 3 and dx ~= 0 then
        row = ui.move(row-2, dx, 3)+2
    elseif node and confirm then
        if node.IsFolder and list:OpenFolder() then
            ui.sound("Decide")
            selectSong()
        elseif #levels == 0 then
            errorText = "Chart unavailable"
        elseif row == 5 then
            toggleFavorite()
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
        if not sleeves[0] then loadCovers() end
        browsePreview()
    end
end

local function rect(x,y,w,h,color)
    ui.image("Light"):SetColor(color)
    ui.sprite("Light",x,y,w,h)
end

local function jacket(offset)
    local sleeve = sleeves[offset]
    if not sleeve then return end
    local pos = offset + slide*math.abs(slide)
    local focus = math.max(0,1-math.abs(pos))
    local size = (148 + 90*focus)*math.min(1,2-math.abs(pos))
    if size < 4 then return end
    local x,y = 640 + math.max(-1.25,math.min(1.25,pos))*363, 263
    local rim = offset == 0 and row == 1 and ui.gold or ui.white
    if sleeve.folder then
        ui.sprite("Crate",x,y,size*1.2,size)
    elseif sleeve.image and sleeve.image.Loaded then
        -- Pull the record out of its sleeve as the selection settles.
        ui.sprite("Record",x+size*.32*focus,y,size*.97,size*.97)
        x = x - size*.17*focus
        rect(x,y,size+12,size+12,rim)
        local image = sleeve.image
        local side = math.min(image.Width, image.Height)
        image:SetScale(size/side,size/side)
        image:DrawRectAtAnchor(x,y,math.floor((image.Width-side)/2),math.floor((image.Height-side)/2),side,side,"center")
    else
        ui.sprite("Record",x,y,size,size)
    end
    if offset ~= 0 and math.abs(slide)<.24 then
        ui.text(sleeve.title,x,383,24,ui.white,289)
    end
end

local function action(x, label, id)
    local active = row == id
    ui.sprite(active and "Focus" or "Row",x,629,304,86)
    ui.text(label,x,637,28,ui.white,240)
end

function draw()
    ui.backdrop()
    if mode == "practice" then return drawPractice() end
    ui.sprite("Panel",640,360,1176,692)
    for i,title in ipairs(tabs) do
        local x = 640+(i-2)*338
        if i == tab then
            if row == 0 then ui.sprite("Focus",x,64,306,76)
            else rect(x,97,268,6,ui.gold) end
        end
        ui.text(title,x,70,29,i == tab and ui.white or ui.blue,250)
    end
    if not list or not node then
        local empty = {"No songs found", "No favorites yet", "No recent songs"}
        ui.sprite("Record",640,303,234,234)
        ui.text(list and empty[tab] or "Scanning songs…",640,492,36)
        return
    end
    if path ~= "" then ui.text((tab == 1 and "<  " or "")..path,115,150,22,ui.blue,348,"left") end
    local chart = levels[difficulty]
    local position = (index+1).." / "..count
    if chart and chart.bpm and chart.bpm > 0 then
        position = math.floor(chart.bpm+.5).." BPM      "..position
    end
    ui.text(errorText or position,1167,150,22,errorText and ui.gold or ui.blue,341,"right")
    jacket(-1)
    jacket(1)
    jacket(0)
    if count > 1 then
        ui.text("<",109,270,42,row == 1 and ui.gold or ui.blue)
        ui.text(">",1171,270,42,row == 1 and ui.gold or ui.blue)
    end
    ui.text(node.SongTitle,640,443,40,ui.white,976)
    if chart then
        local first,n,step,left = slots()
        local colors = {ui.blue,ui.gold,ui.coral,ui.white,ui.blue}
        if #levels > 5 then
            ui.text("<",109,529,36,ui.gold)
            ui.text(">",1171,529,36,ui.gold)
        end
        for i=0,n-1 do
            local entry, selected = levels[first+i], difficulty == first+i
            local x, w = left+i*step,step-14
            local color = colors[entry.id+1]
            if selected then
                if row == 2 then rect(x,521,w+10,94,ui.white) end
                rect(x,521,w,84,color)
            else
                ui.sprite("Row",x,521,w,84)
                rect(x,482,w,5,color)
            end
            ui.text(entry.label,x,518,24,selected and ui.ink or ui.white,w-16)
            ui.text("Lv. "..entry.level,x,554,21,selected and ui.ink or color,w-16)
        end
        action(316,"Play",3)
        action(640,"Practice",4)
        action(964,favorite and (row == 5 and "Remove" or "Saved") or "Favorite",5)
        ui.image("Heart"):SetColor(favorite and (row == 5 and ui.white or ui.coral) or ui.blue)
        ui.sprite("Heart",858,629,30,30)
    elseif sleeves[0] then
        local folder = sleeves[0]
        ui.text(errorText or folder.total..(folder.total == 1 and " song" or " songs"),640,502,28,ui.gold)
        ui.text(table.concat(folder.sample or {}, "     /     "),640,551,23,ui.blue,943)
        action(640,"Open",1)
    end
end
