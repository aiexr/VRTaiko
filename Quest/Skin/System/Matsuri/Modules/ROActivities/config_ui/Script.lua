local ui = require("harbor")
local rows, selected = {}, 1
local firstY, stride, backY = 108, 74, 687

function reload(model)
    rows = {}
    local labels = {
        ["Import .osz"]="Import .osz", ["Import osu! folder"]="Import osu! folder",
        ["Refresh rate"]="Refresh rate",
        [LANG:GetString("SETTINGS_SYSTEM_RELOADSONG")]="Reload songs",
        [LANG:GetString("SETTINGS_SYSTEM_MASTERVOL")]="Master volume",
        [LANG:GetString("SETTINGS_SYSTEM_SEVOL")]="Effects",
        [LANG:GetString("SETTINGS_SYSTEM_SONGVOL")]="Music",
        [LANG:GetString("SETTINGS_GAME_GLOBALOFFSET")]="Timing offset (ms)"
    }
    for i=0,model.Options.Count-1 do
        local opt = model.Options[i]
        if labels[opt.Name] then rows[#rows+1] = {name=labels[opt.Name], option=opt} end
    end
    selected = math.min(selected, #rows)
end

function activate(model)
    ui.load()
    reload(model)
end

function update()
    if ui.cancel() then return "exit" end
    selected = ui.move(selected, ui.axis(false), #rows)
    local pixel = INPUT:CabinetClick()-1
    local clicked = false
    local x,y = pixel%1280,math.floor(pixel/1280)
    if pixel >= 0 and math.abs(x-400) <= 315 then
        if math.abs(y-backY) < 26 and x < 290 then return "exit" end
        local i = math.floor((y-firstY)/stride+.5)+1
        if rows[i] then selected, clicked = i, true end
    end
    if not rows[selected] then return end
    local opt = rows[selected].option
    if opt.Kind == "Action" then
        if clicked or ui.confirm() then ui.sound("Decide"); opt:Activate() end
    else
        local delta = ui.axis(true)
        if clicked and x >= 490 then delta = x < 581 and -1 or 1 end
        if delta ~= 0 then
            if opt.Kind == "Choice" then opt:SetIndex((opt.Index+delta)%opt.ChoiceCount)
            else opt:Add(delta) end
            ui.sound("Move")
        end
    end
end

function draw()
    ui.backdrop()
    ui.sprite("Panel", 400, 360, 800, 720)
    ui.text("Settings", 99, 49, 36, ui.gold, 540, "left")
    for i,row in ipairs(rows) do
        local value = row.option.Kind ~= "Action" and ("<  " .. row.option:Display() .. "  >") or nil
        ui.row(400, firstY+(i-1)*stride, 630, row.name, i == selected, value)
    end
    ui.text("B   Back", 179, backY, 25)
end
