local ui = require("harbor")
local scores = {}
local history, selected, first
local visible = 5
local statuses = {"Finished", "Assisted", "Clear", "Full combo", "Perfect"}

function scores.open(entry)
    history = entry.source:GetChart(entry.id):GetLocalScores(0)
    selected, first = 0, 0
    ui.sound("Decide")
end

function scores.update(x,y)
    if ui.cancel() or ui.confirm() or (x and x>=963 and x<=1188 and y>=576 and y<=665) then
        history = nil
        ui.sound("Cancel")
        return true
    end
    if not history or history.Count == 0 then return end
    local delta = ui.axis(false)
    local target = selected + delta + visible*ui.axis(true)
    if x and x>=100 and x<=579 then
        if y>=177 and y<577 then
            local i = first + math.floor((y-177)/80)
            if i < history.Count then target = i end
        elseif y>=581 and y<=662 then
            if x<=239 then target = selected-visible
            elseif x>=440 then target = selected+visible end
        end
    end
    target = math.max(0,math.min(history.Count-1,target))
    if selected ~= target then
        selected = target
        first = math.floor(selected/visible)*visible
        ui.sound("Move")
    end
end

function scores.draw(title,entry)
    ui.sprite("Panel",640,360,1176,692)
    ui.text(title,78,85,34,ui.white,675,"left")
    ui.text(entry.label.."   Lv. "..entry.level,1205,85,29,ui.blue,425,"right")
    ui.text("Local scores",80,148,26,ui.blue,325,"left")
    ui.sprite("Row",1075,620,223,86)
    ui.text("Back",1075,627,28)
    if not history or history.Count == 0 then
        ui.text(history and "No scores yet" or "Scores unavailable",640,357,36)
        return
    end

    local count = history.PlayCount
    ui.text(count..(count==1 and " play" or " plays"),597,148,23,ui.white,220,"right")
    for i=first,math.min(first+visible,history.Count)-1 do
        local run, y = history:Get(i),217+80*(i-first)
        local active = i==selected
        ui.sprite(active and "Focus" or "Row",340,y,477,78)
        ui.text(run.Number and "Play "..run.Number or "Best",104,y+6,23,active and ui.white or ui.blue,196,"left")
        ui.text(run.Points,591,y+8,32,ui.white,230,"right")
    end
    if history.Count>visible then
        ui.text("<",166,628,30,ui.blue)
        ui.text((selected+1).." / "..history.Count,340,628,23)
        ui.text(">",510,628,30,ui.blue)
    end

    local run = history:Get(selected)
    ui.text("Personal best",610,148,26,ui.gold,294,"left")
    ui.text(history.Best.Points,1205,151,34,ui.gold,277,"right")
    ui.sprite("Row",911,372,550,425)
    ui.text(run.Clear and statuses[run.Clear+2] or "Best",634,231,31,ui.white,284,"left")
    local delta = run.Points-history.Best.Points
    ui.text(delta==0 and "PB" or tostring(delta),1188,231,29,delta==0 and ui.gold or ui.coral,219,"right")
    local values = {run.Good,run.Ok,run.Miss,run.Combo,run.Rolls}
    for i,name in ipairs({"Good","OK","Miss","Max combo","Drumroll"}) do
        local y = 241+i*52
        ui.text(name,636,y,25,ui.blue,266,"left")
        ui.text(values[i],1187,y,28,ui.white,206,"right")
    end
    if run.View then
        ui.text(run.View,611,628,23,ui.blue,210,"left")
        ui.text("Speed "..run.Speed.."%",971,628,21,ui.white,165,"right")
    end
end

return scores
