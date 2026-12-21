local ui = require("harbor")
local rows, selected = {}, 1

function reload(model)
    rows = {}
    local labels = {
        ["Import .osz"]="Import .osz", ["Import osu! folder"]="Import osu! folder",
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
    if not rows[selected] then return end
    local opt = rows[selected].option
    if opt.Kind == "Action" then
        if ui.confirm() then ui.sound("Decide"); opt:Activate() end
    else
        local delta = ui.axis(true)
        if delta ~= 0 then opt:Add(delta); ui.sound("Move") end
    end
end

function draw()
    ui.backdrop()
    ui.sprite("Panel", 400, 360, 800, 720)
    ui.text("Settings", 99, 78, 40, ui.gold, 540, "left")
    for i,row in ipairs(rows) do
        local value = row.option.Kind == "Int" and ("<  " .. row.option:Display() .. "  >") or nil
        ui.row(400, 76+i*74, 630, row.name, i == selected, value)
    end
    ui.text("B   Back", 179, 652, 25)
end
