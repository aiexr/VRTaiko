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
    local id = levels[difficulty].id
    local mounted
    if practice then
        mounted = node:MountPractice(id, start * 1000, speed)
    else
        mounted = node:MountIfNotLocked(id)
    end
    if not mounted then
        errorText = node.IsLocked and "Locked" or "Chart unavailable"
        return
    end
    closePreview()
    ui.sound("Decide")
    return Exit("play")
end

local function practiceOptions()
    if ui.cancel() then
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
    ui.text(node.Title, 400, 151, 36, ui.white, 635)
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

local function loadCovers()
    clearCovers()
    for offset=-1,1 do
        if offset == 0 or list.PageCount > 1 then
            local item = list:GetSongNodeAtOffset(offset)
            if item then
                sleeves[offset] = {title=item.Title, folder=item.IsFolder,
                    image=item.HasPreimage and item:GetPreimage() or nil}
            end
        end
    end
end

local function selectSong()
    closePreview()
    clearCovers()
    delay, row = .24, 1
    start, speed = 0, 100
    node = list:GetSelectedSongNode()
    levels, difficulty, errorText = {}, 1, nil
    if node and node.IsSong then
        for d=0,4 do
            local chart = node:GetChart(d)
            if chart then levels[#levels+1] = {id=d, level=chart.Level, bpm=chart.BPM} end
        end
    end
end

local function refresh()
    local settings = GenerateSongListSettings()
    settings.AppendMainRandomBox, settings.AppendSubRandomBoxes = false, false
    settings.SubBackBoxFrequency, settings.FlattenOpenedFolders = 0, false
    settings.ModuloPagination, settings.ModuloMovement = true, true
    settings.MandatoryDifficultyMatchAll = false
    settings:SetMandatoryDifficultyList({0,1,2,3,4})
    list = RequestSongList(settings)
    selectSong()
end

function activate()
    ui.load()
    mode, row, delay = "songs", 1, .24
    if IsSongsEnumDone() and not list then refresh() end
end

function deactivate()
    closePreview()
    clearCovers()
end

function afterSongEnum()
    deactivate()
    mode, list, node = "songs", nil, nil
end

-- Wait for the selection to settle before opening a file. Keep only the
-- visible jackets alive, even when scrolling through a large library.
local function browsePreview()
    if delay then
        delay = delay - fps.deltaTime
        if delay > 0 then return end
        delay = nil
        if #levels == 0 or node.IsLocked then return end
        local path = node:GetChart(levels[difficulty].id).AudioPath
        if not path or path == "" then return end
        preview = SOUND:CreatePreviewFromAbsolutePath(path)
        remaining = nil
    end
    if not preview or not preview.Loaded then return end
    if not remaining then
        if preview.DurationMs <= 0 then closePreview(); return end
        local offset = node.DemoStart or 0
        preview:SetVolumePercent(65)
        preview:Play()
        preview:SetTimestampMs(offset >= 0 and offset < preview.DurationMs and offset or 0)
        remaining = 12
    else
        remaining = remaining - fps.deltaTime
        if remaining <= 0 then closePreview() end
    end
end

function update()
    if mode == "practice" then return practiceOptions() end
    if ui.cancel() then
        ui.sound("Cancel")
        if list and list:CloseFolder() then selectSong() else
            deactivate()
            return Exit("title")
        end
        return
    end
    if not IsSongsEnumDone() then return end
    if not list then refresh() end
    if not node then return end
    slide = slide > 0 and math.max(0,slide-fps.deltaTime*5) or math.min(0,slide+fps.deltaTime*5)
    local dx, dy = ui.axis(true), ui.axis(false)
    if #levels > 0 then
        row = ui.move(row, dy, 4)
    end
    if dx ~= 0 then
        if row == 1 and list.PageCount > 1 then
            list:Move(dx)
            selectSong()
            slide = dx
            ui.sound("Move")
        elseif row == 2 and #levels > 1 then
            difficulty = ui.move(difficulty, dx, #levels)
            closePreview()
            delay, start = .24, 0
        elseif row >= 3 then
            row = ui.move(row-2, dx, 2)+2
        end
    end
    if not sleeves[0] then loadCovers() end
    if ui.confirm() then
        if node.IsFolder and list:OpenFolder() then
            ui.sound("Decide")
            selectSong()
        elseif #levels == 0 then
            errorText = "Chart unavailable"
        elseif node.IsLocked then
            errorText = "Locked"
        elseif row < 3 then
            row = 3
            ui.sound("Decide")
        elseif row == 3 then
            return launch(false)
        else
            local path = node:GetChart(levels[difficulty].id).AudioPath
            if not path or path == "" then errorText = "Audio unavailable"; return end
            closePreview()
            mode, row, duration, remaining = "practice", 1, nil, 0
            preview = SOUND:CreatePreviewFromAbsolutePath(path)
        end
        return
    end
    browsePreview()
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
    local size = (162 + 82*focus)*math.min(1,2-math.abs(pos))
    if size < 4 then return end
    local x,y = 640 + math.max(-1.23, math.min(1.23,pos))*340, 214
    rect(x,y,size+14,size+14,offset == 0 and (row == 1 and ui.gold or ui.white) or ui.blue)
    local image = sleeve.image
    if image and image.Loaded then
        local side = math.min(image.Width, image.Height)
        image:SetScale(size/side,size/side)
        image:DrawRectAtAnchor(x,y,math.floor((image.Width-side)/2),math.floor((image.Height-side)/2),side,side,"center")
    else
        rect(x,y,size,size,ui.ink)
        if sleeve.folder then
            ui.text("Folder",x,y+8,25,ui.gold,size-20)
        else
            local pattern = ui.image("1_Title/Background")
            pattern:SetScale(size/600,size/600)
            pattern:DrawRectAtAnchor(x,y,680,60,600,600,"center")
            pattern:SetScale(1,1)
        end
    end
    if offset ~= 0 and math.abs(slide)<.28 then ui.text(sleeve.title,x,340,23,ui.white,265) end
end

function draw()
    ui.backdrop()
    if mode == "practice" then return drawPractice() end
    ui.sprite("Panel",640,360,1152,674)
    ui.text("Song Select",640,65,28,ui.white)
    if not list or not node then
        ui.text(list and "No songs found" or "Scanning songs…",640,348,32)
        return
    end
    jacket(-1)
    jacket(1)
    jacket(0)
    if list.PageCount > 1 then
        local color = row == 1 and ui.gold or ui.white
        ui.text("<",149,224,45,color)
        ui.text(">",1131,224,45,color)
    end
    ui.text(node.Title,640,396,39,ui.white,930)
    local chart = levels[difficulty]
    local position = (list.PageIndex+1).." / "..list.PageCount
    if chart then
        local bpm = chart.bpm and chart.bpm > 0 and (math.floor(chart.bpm+.5).." BPM     ") or ""
        ui.text(errorText or (bpm..position),640,453,23,ui.blue)
        local name = names[chart.id+1].."    Lv. "..chart.level
        if #levels > 1 then name = "<     "..name.."     >" end
        ui.text(name,640,519,30,row == 2 and ui.gold or ui.white,900)
        ui.row(485,606,290,"Play",row == 3)
        ui.row(795,606,290,"Practice",row == 4)
    else
        ui.text(errorText or position,640,451,25,ui.blue)
        ui.row(640,561,326,"Open",true)
    end
end
