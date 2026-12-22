local ui = require("harbor")
local selection = 1
local choices = {"Play", "Settings", "Quit"}

function activate()
    ui.load()
    CONFIG.PlayerCount = 1
    CONFIG.IsAIBattleMode = false
    CONFIG.IsTrainingMode = false
    CONFIG:SetGameType(0, 0)
    GetSaveFile(0).SelectedHitsounds = "Matsuri"
    CONFIG:SetAutoStatus(0, false)
end

function update()
    local count = CONFIG.ArcadeMode and 4 or CONFIG.HorizontalTrack and 5 or 6
    selection = ui.move(selection, ui.axis(false), count)
    local confirm = ui.confirm()
    local click = INPUT:CabinetClick()-1
    if click >= 0 and math.abs(click%1280-324) <= 255 then
        for i=1,count do
            local y = i <= 3 and 116+i*80 or 459+(i-4)*80
            if math.abs(math.floor(click/1280)-y) <= 37 then selection, confirm = i, true end
        end
    end
    if selection >= 4 and (confirm or ui.axis(true) ~= 0) then
        if selection == 4 then CONFIG.ArcadeMode = not CONFIG.ArcadeMode
        elseif selection == 5 then CONFIG.HorizontalTrack = not CONFIG.HorizontalTrack
        else CONFIG.HitAhead = not CONFIG.HitAhead end
        ui.sound("Move")
    elseif confirm then
        ui.sound("Decide")
        if selection == 1 then return Exit("stage", "songs") end
        return Exit("legacy", selection == 2 and "config" or "exit")
    end
    if ui.cancel() then selection = 1 end
end

function draw()
    ui.backdrop()
    ui.sprite("Panel",330,360,660,720)
    ui.text("VRTaiko",324,101,72,ui.white,526)
    for i, name in ipairs(choices) do ui.row(324,116+i*80,510,name,i == selection) end
    ui.row(324,459,510,"Arcade mode",selection == 4)
    local box = ui.image("Light")
    box:SetColor(ui.white)
    ui.sprite("Light",516,459,38,38)
    box:SetColor(ui.ink)
    ui.sprite("Light",516,459,30,30)
    if CONFIG.ArcadeMode then
        box:SetColor(ui.gold)
        for i=0,6 do ui.sprite("Light",506+i,458+i,5,5) end
        for i=1,14 do ui.sprite("Light",512+i,464-i,5,5) end
    else
        local direction = CONFIG.HorizontalTrack and "Right to left" or "Toward you"
        ui.row(324,539,510,"Track",selection == 5)
        ui.text(direction,528,546,25,ui.white,267,"right")
        if not CONFIG.HorizontalTrack then
            ui.row(324,619,510,"Hit point",selection == 6)
            ui.text(CONFIG.HitAhead and "Ahead" or "On drum",528,626,25,ui.white,222,"right")
        end
    end
end
