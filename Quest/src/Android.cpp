#include "Audio.hpp"
#include "Renderer.hpp"
#include <android/asset_manager_jni.h>
#include <android/log.h>
#include <android_native_app_glue.h>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <thread>
#include <chrono>
#include <memory>
#include <stdexcept>

namespace vr
{
#define LOG(...) __android_log_print(ANDROID_LOG_INFO, "OpenTaikoVR", __VA_ARGS__)

void check(XrResult result, const char* operation)
{
    if (XR_FAILED(result))
        throw std::runtime_error(std::string(operation) + " failed " + std::to_string(result));
}

static XrPath path(XrInstance instance, const char* name)
{
    XrPath value;
    XR(xrStringToPath(instance,name,&value));
    return value;
}

static bool supportsRefreshRate()
{
    uint32_t count=0;
    if (XR_FAILED(xrEnumerateInstanceExtensionProperties(nullptr,0,&count,nullptr))) return false;
    std::vector<XrExtensionProperties> extensions(count,{XR_TYPE_EXTENSION_PROPERTIES});
    if (XR_FAILED(xrEnumerateInstanceExtensionProperties(nullptr,count,&count,extensions.data()))) return false;
    for (const auto& extension : extensions)
        if (std::strcmp(extension.extensionName,XR_FB_DISPLAY_REFRESH_RATE_EXTENSION_NAME)==0) return true;
    return false;
}

struct Controls
{
    XrActionSet set{};
    XrAction posture[2]{}, aim[2]{}, trigger[2]{}, center{}, pitch{}, speed{}, stick[2]{}, horizontal{}, back{}, ok{}, haptic[2]{};
    XrSpace hands[2]{}, pointer[2]{};
    bool pressed[2]{};

    void init(XrInstance instance, XrSession session)
    {
        XrActionSetCreateInfo info{XR_TYPE_ACTION_SET_CREATE_INFO};
        std::snprintf(info.actionSetName,sizeof(info.actionSetName),"rhythm");
        std::snprintf(info.localizedActionSetName,sizeof(info.localizedActionSetName),"Rhythm");
        XR(xrCreateActionSet(instance,&info,&set));
        std::vector<XrActionSuggestedBinding> bindings;
        auto bind = [&](int hand, const char* name, const char* component, XrActionType type)
        {
            XrActionCreateInfo create{XR_TYPE_ACTION_CREATE_INFO};
            create.actionType = type;
            std::snprintf(create.actionName,sizeof(create.actionName),"%s_%s",hand ? "right" : "left",name);
            std::snprintf(create.localizedActionName,sizeof(create.localizedActionName),"%s %s",hand ? "Right" : "Left",name);
            XrAction action;
            XR(xrCreateAction(set,&create,&action));
            std::string binding = hand ? "/user/hand/right/" : "/user/hand/left/";
            binding += type == XR_ACTION_TYPE_VIBRATION_OUTPUT ? "output/" : "input/";
            binding += component;
            bindings.push_back({action,path(instance,binding.c_str())});
            return action;
        };
        for (int h = 0; h < 2; ++h)
        {
            stick[h] = bind(h,"scroll","thumbstick/y",XR_ACTION_TYPE_FLOAT_INPUT);
            haptic[h] = bind(h,"pulse","haptic",XR_ACTION_TYPE_VIBRATION_OUTPUT);
            aim[h] = bind(h,"point","aim/pose",XR_ACTION_TYPE_POSE_INPUT);
            trigger[h] = bind(h,"trigger","trigger/value",XR_ACTION_TYPE_FLOAT_INPUT);
            posture[h] = bind(h,"pose","grip/pose",XR_ACTION_TYPE_POSE_INPUT);
        }
        center = bind(0,"center","y/click",XR_ACTION_TYPE_BOOLEAN_INPUT);
        speed = bind(0,"speed","menu/click",XR_ACTION_TYPE_BOOLEAN_INPUT);
        pitch = bind(0,"pitch","x/click",XR_ACTION_TYPE_BOOLEAN_INPUT);
        ok = bind(1,"confirm","a/click",XR_ACTION_TYPE_BOOLEAN_INPUT);
        back = bind(1,"back","b/click",XR_ACTION_TYPE_BOOLEAN_INPUT);
        horizontal = bind(0,"adjust","thumbstick/x",XR_ACTION_TYPE_FLOAT_INPUT);
        XrInteractionProfileSuggestedBinding suggested{XR_TYPE_INTERACTION_PROFILE_SUGGESTED_BINDING};
        suggested.interactionProfile = path(instance,"/interaction_profiles/oculus/touch_controller");
        suggested.countSuggestedBindings = bindings.size();
        suggested.suggestedBindings = bindings.data();
        XR(xrSuggestInteractionProfileBindings(instance,&suggested));
        XrSessionActionSetsAttachInfo attach{XR_TYPE_SESSION_ACTION_SETS_ATTACH_INFO};
        attach.countActionSets = 1;
        attach.actionSets = &set;
        XR(xrAttachSessionActionSets(session,&attach));
        auto space = [&](XrAction action, XrSpace& result)
        {
            XrActionSpaceCreateInfo create{XR_TYPE_ACTION_SPACE_CREATE_INFO};
            create.action = action;
            create.poseInActionSpace = Identity;
            XR(xrCreateActionSpace(session,&create,&result));
        };
        space(posture[0],hands[0]);
        space(posture[1],hands[1]);
        for (int h = 0; h < 2; ++h) space(aim[h],pointer[h]);
    }

    Input sample(XrSession session, XrSpace local, XrTime time, const XrPosef& origin, bool browsing)
    {
        XrActiveActionSet active{set,XR_NULL_PATH};
        XrActionsSyncInfo sync{XR_TYPE_ACTIONS_SYNC_INFO};
        sync.countActiveActionSets = 1;
        sync.activeActionSets = &active;
        XR(xrSyncActions(session,&sync));
        auto analog = [&](XrAction action)
        {
            XrActionStateGetInfo get{XR_TYPE_ACTION_STATE_GET_INFO,nullptr,action};
            XrActionStateFloat state{XR_TYPE_ACTION_STATE_FLOAT};
            XR(xrGetActionStateFloat(session,&get,&state));
            return state.isActive ? state.currentState : 0.f;
        };
        auto button = [&](XrAction action)
        {
            XrActionStateGetInfo get{XR_TYPE_ACTION_STATE_GET_INFO,nullptr,action};
            XrActionStateBoolean state{XR_TYPE_ACTION_STATE_BOOLEAN};
            XR(xrGetActionStateBoolean(session,&get,&state));
            return state.isActive && state.currentState;
        };
        Input input;
        input.back = button(back);
        input.ok = button(ok);
        input.center = button(center);
        input.speed = button(speed);
        input.pitch = button(pitch);
        input.y = analog(stick[0]);
        if (browsing && std::abs(input.y)<.35f) input.y=analog(stick[1]);
        input.x = analog(horizontal);
        auto inv = inverse(rotation(origin.orientation));
        for (int h=0; h<2; ++h)
        {
            float pull=analog(trigger[h]);
            pressed[h] = pull >= (pressed[h] ? .35f : .65f);
            input.trigger[h] = pressed[h];
            XrSpaceLocation grip{XR_TYPE_SPACE_LOCATION}, ray{XR_TYPE_SPACE_LOCATION};
            XR(xrLocateSpace(hands[h],local,time,&grip));
            XR(xrLocateSpace(pointer[h],local,time,&ray));
            if (!(grip.locationFlags & XR_SPACE_LOCATION_POSITION_TRACKED_BIT) ||
                !(ray.locationFlags & XR_SPACE_LOCATION_ORIENTATION_TRACKED_BIT)) continue;
            auto base = rotate(inv,relative(grip.pose.position,origin.position));
            input.hands[h] = {base,inv*rotation(ray.pose.orientation),true};
        }
        return input;
    }
};

class App
{
    XrInstance instance{};
    XrSession session{};
    XrTime lastFrame = 0;
    XrSpace local{};
    XrPosef origin = Identity;
    XrSessionState state = XR_SESSION_STATE_UNKNOWN;
    PFN_xrEnumerateDisplayRefreshRatesFB enumerateRates{};
    PFN_xrRequestDisplayRefreshRateFB requestRate{};
    float preferredRate=0;
    bool hapticError[2]{};
    bool running = false, anchored = false, exit = false;
    Controls controls;
    std::unique_ptr<Renderer> renderer;
    Drum game;
    std::unique_ptr<Audio> audio;
    GLuint screen=0;
    float aspect=0;

    void pause()
    {
        game.resetTracking();
        game.metronome=false;
        lastFrame=0;
    }

    void events()
    {
        for (;;)
        {
            XrEventDataBuffer event{XR_TYPE_EVENT_DATA_BUFFER};
            auto result = xrPollEvent(instance,&event);
            if (result == XR_EVENT_UNAVAILABLE) return;
            XR(result);
            if (event.type == XR_TYPE_EVENT_DATA_INSTANCE_LOSS_PENDING) { exit = true; return; }
            if (event.type == XR_TYPE_EVENT_DATA_REFERENCE_SPACE_CHANGE_PENDING)
            {
                pause();
                anchored = false;
            }
            if (event.type == XR_TYPE_EVENT_DATA_DISPLAY_REFRESH_RATE_CHANGED_FB)
            {
                LOG("Display now %.2f Hz",reinterpret_cast<XrEventDataDisplayRefreshRateChangedFB*>(&event)->toDisplayRefreshRate);
                continue;
            }
            if (event.type != XR_TYPE_EVENT_DATA_SESSION_STATE_CHANGED) continue;
            state = reinterpret_cast<XrEventDataSessionStateChanged*>(&event)->state;
            LOG("OpenXR state %d",state);
            if (state != XR_SESSION_STATE_FOCUSED) pause();
            else if (preferredRate>0) setRefreshRate(preferredRate);
            if (state == XR_SESSION_STATE_READY)
            {
                XrSessionBeginInfo begin{XR_TYPE_SESSION_BEGIN_INFO};
                begin.primaryViewConfigurationType = Stereo;
                XR(xrBeginSession(session,&begin));
                running = true;
                anchored = false;
            }
            if (state == XR_SESSION_STATE_STOPPING)
            {
                XR(xrEndSession(session));
                running = false;
            }
            if (state == XR_SESSION_STATE_EXITING || state == XR_SESSION_STATE_LOSS_PENDING) exit = true;
        }
    }

    void update(XrTime time)
    {
        auto next = controls.sample(session,local,time,origin,game.songScroll && !game.pitch.editing);
        float dt = lastFrame ? float(time-lastFrame)*1.e-9f : 0.f;
        lastFrame = time;
        if (next.center && !game.input.center)
        {
            anchored = false;
            game.resetTracking();
            game.input.center = true;
            return;
        }
        game.update(next,dt);
        if (audio && game.tick) audio->play(2);
        for (int h=0; h<2; ++h)
        {
            const Pulse& pulse=game.pulses[h];
            if (!pulse.nanoseconds) continue;
            if (audio) audio->play(game.rim[h] ? 1 : 0);
            XrHapticActionInfo action{XR_TYPE_HAPTIC_ACTION_INFO,nullptr,controls.haptic[h]};
            XrHapticVibration vibration{XR_TYPE_HAPTIC_VIBRATION,nullptr,pulse.nanoseconds,XR_FREQUENCY_UNSPECIFIED,pulse.amplitude};
            XrResult result=xrApplyHapticFeedback(session,&action,reinterpret_cast<const XrHapticBaseHeader*>(&vibration));
            if (result!=XR_SUCCESS && !hapticError[h])
                LOG("Haptic feedback unavailable on %s controller (%d)",h ? "right" : "left",result);
            hapticError[h]=result!=XR_SUCCESS;
        }
    }

    void frame()
    {
        XrFrameState frame{XR_TYPE_FRAME_STATE};
        XR(xrWaitFrame(session,nullptr,&frame));
        XR(xrBeginFrame(session,nullptr));
        XrFrameEndInfo end{XR_TYPE_FRAME_END_INFO};
        end.displayTime = frame.predictedDisplayTime;
        end.environmentBlendMode = XR_ENVIRONMENT_BLEND_MODE_OPAQUE;
        XrCompositionLayerProjection layer{XR_TYPE_COMPOSITION_LAYER_PROJECTION};
        XrCompositionLayerProjectionView eyes[2];
        auto header = reinterpret_cast<const XrCompositionLayerBaseHeader*>(&layer);
        XrView views[2] = {{XR_TYPE_VIEW},{XR_TYPE_VIEW}};
        XrViewState pose{XR_TYPE_VIEW_STATE};
        XrViewLocateInfo locate{XR_TYPE_VIEW_LOCATE_INFO,nullptr,Stereo,end.displayTime,local};
        uint32_t count = 0;
        if (frame.shouldRender) XR(xrLocateViews(session,&locate,&pose,2,&count,views));
        constexpr auto valid = XR_VIEW_STATE_ORIENTATION_VALID_BIT | XR_VIEW_STATE_POSITION_VALID_BIT;
        if (count == 2 && (pose.viewStateFlags & valid) == valid)
        {
            if (!anchored)
            {
                auto a = views[0].pose.position, b = views[1].pose.position;
                origin.position = {(a.x+b.x)/2,(a.y+b.y)/2,(a.z+b.z)/2};
                auto forward = rotate(rotation(views[0].pose.orientation),{0,0,-1});
                float angle = std::atan2(-forward.x,-forward.z) / 2;
                origin.orientation = {0,std::sin(angle),0,std::cos(angle)};
                anchored = true;
                LOG("Stereo origin set");
            }
            if (state == XR_SESSION_STATE_FOCUSED) update(end.displayTime);
            renderer->render(game,origin,views,eyes,screen,aspect);
            layer.space = local;
            layer.viewCount = 2;
            layer.views = eyes;
            end.layerCount = 1;
            end.layers = &header;
        }
        else pause();
        XR(xrEndFrame(session,&end));
    }

public:
    explicit App(const char* filesDir) : game(filesDir) {}

    int refreshRates(uint32_t capacity, float* rates) const
    {
        uint32_t count=0;
        if (!enumerateRates || !requestRate || XR_FAILED(enumerateRates(session,capacity,&count,rates))) return 0;
        return static_cast<int>(count);
    }

    bool setRefreshRate(float hz)
    {
        if (!requestRate) return false;
        // The host restores preferences before the session has focus.
        if (state==XR_SESSION_STATE_FOCUSED)
        {
            XrResult result=requestRate(session,hz);
            if (XR_FAILED(result))
            {
                LOG("Display request %.2f Hz failed: %d",hz,result);
                return false;
            }
        }
        preferredRate=hz;
        return true;
    }

    void initialize(JavaVM* vm, jobject activity, AAssetManager* assets)
    {
        PFN_xrInitializeLoaderKHR initialize = nullptr;
        XR(xrGetInstanceProcAddr(XR_NULL_HANDLE,"xrInitializeLoaderKHR",
                                 reinterpret_cast<PFN_xrVoidFunction*>(&initialize)));
        XrLoaderInitInfoAndroidKHR loader{XR_TYPE_LOADER_INIT_INFO_ANDROID_KHR,nullptr,vm,activity};
        XR(initialize(reinterpret_cast<const XrLoaderInitInfoBaseHeaderKHR*>(&loader)));
        XrInstanceCreateInfoAndroidKHR android{XR_TYPE_INSTANCE_CREATE_INFO_ANDROID_KHR,nullptr,vm,activity};
        bool refresh=supportsRefreshRate();
        const char* extensions[] = {XR_KHR_ANDROID_CREATE_INSTANCE_EXTENSION_NAME,
                                    XR_KHR_OPENGL_ES_ENABLE_EXTENSION_NAME,
                                    XR_FB_DISPLAY_REFRESH_RATE_EXTENSION_NAME};
        XrInstanceCreateInfo info{XR_TYPE_INSTANCE_CREATE_INFO,&android};
        info.applicationInfo.apiVersion = XR_MAKE_VERSION(1,0,34);
        std::snprintf(info.applicationInfo.applicationName,sizeof(info.applicationInfo.applicationName),"VRTaiko");
        info.enabledExtensionCount = refresh ? 3 : 2;
        info.enabledExtensionNames = extensions;
        XR(xrCreateInstance(&info,&instance));
        if (refresh)
        {
            xrGetInstanceProcAddr(instance,"xrEnumerateDisplayRefreshRatesFB",
                                  reinterpret_cast<PFN_xrVoidFunction*>(&enumerateRates));
            xrGetInstanceProcAddr(instance,"xrRequestDisplayRefreshRateFB",
                                  reinterpret_cast<PFN_xrVoidFunction*>(&requestRate));
        }
        XrSystemId system;
        XrSystemGetInfo get{XR_TYPE_SYSTEM_GET_INFO,nullptr,XR_FORM_FACTOR_HEAD_MOUNTED_DISPLAY};
        XR(xrGetSystem(instance,&get,&system));
        renderer = std::make_unique<Renderer>();
        renderer->init(instance,system,assets);
        XrSessionCreateInfo create{XR_TYPE_SESSION_CREATE_INFO,&renderer->binding,0,system};
        XR(xrCreateSession(instance,&create,&session));
        XrReferenceSpaceCreateInfo space{XR_TYPE_REFERENCE_SPACE_CREATE_INFO,nullptr,XR_REFERENCE_SPACE_TYPE_LOCAL,Identity};
        XR(xrCreateReferenceSpace(session,&space,&local));
        controls.init(instance,session);
        renderer->createEyes(instance,system,session);
    }

    int64_t presentGame(GLuint texture, float aspect, int score, int combo, int menu, Track track)
    {
        game.score=score;
        game.combo=combo;
        game.menu=menu!=0;
        game.pointerAspect=(menu&2) ? aspect : 0;
        game.songScroll=(menu&4)!=0;
        game.track=track;
        auto events=present(texture,aspect);
        game.track={};
        return events;
    }

    int64_t present(GLuint texture, float ratio, InstallPhase phase=InstallPhase::Off, int percent=0)
    {
        if (game.installation != phase) game.resetTracking();
        game.installation = phase;
        game.percent = percent;
        events();
        if (exit) return -1;
        if (!running)
        {
            std::this_thread::sleep_for(std::chrono::milliseconds(12));
            return 0;
        }
        game.screenClick=0;
        game.keys={};
        screen=texture;
        aspect=ratio;
        renderer->makeCurrent();
        frame();
        glFinish();
        if (phase != InstallPhase::Off)
            return game.keys[2] == Escape ? -1 : game.keys[2] == Enter ? 1 : 0;
        uint32_t result=0;
        for (int i=0; i<4; ++i) result |= uint32_t(game.keys[i]) << (8*i);
        return (int64_t(game.screenClick)<<32) | result;
    }

    void run(android_app* app)
    {
        auto activity=app->activity;
        initialize(activity->vm,activity->clazz,activity->assetManager);
        audio=std::make_unique<Audio>();
        app->userData = this;
        app->onAppCmd = [](android_app* app, int32_t cmd)
        {
            if (cmd == APP_CMD_PAUSE) static_cast<App*>(app->userData)->pause();
        };
        while (!app->destroyRequested && !exit)
        {
            android_poll_source* source = nullptr;
            while (ALooper_pollOnce(running ? 0 : 25,nullptr,nullptr,reinterpret_cast<void**>(&source)) >= 0)
            {
                if (source) source->process(app,source);
                if (app->destroyRequested) return;
            }
            events();
            if (running && !exit) frame();
        }
    }

    ~App()
    {
        renderer.reset();
        if (session) xrDestroySession(session);
        if (controls.set) xrDestroyActionSet(controls.set);
        if (instance) xrDestroyInstance(instance);
    }
};
}

void android_main(android_app* app)
{
    auto activity = app->activity;
    JNIEnv* env = nullptr;
    activity->vm->AttachCurrentThread(&env,nullptr);
    try
    {
        vr::App game(activity->internalDataPath);
        game.run(app);
    }
    catch (const std::exception& e)
    {
        __android_log_print(ANDROID_LOG_ERROR,"OpenTaikoVR","%s",e.what());
    }
    app->onAppCmd = nullptr;
    activity->vm->DetachCurrentThread();
    if (!app->destroyRequested) ANativeActivity_finish(activity);
    while (!app->destroyRequested)
    {
        android_poll_source* source = nullptr;
        if (ALooper_pollOnce(-1,nullptr,nullptr,reinterpret_cast<void**>(&source)) >= 0 && source)
            source->process(app,source);
    }
}

// The managed host owns its own EGL context. Restore it before OpenTaiko renders again.
struct RestoreContext
{
    EGLDisplay display=eglGetCurrentDisplay();
    EGLSurface draw=eglGetCurrentSurface(EGL_DRAW), read=eglGetCurrentSurface(EGL_READ);
    EGLContext context=eglGetCurrentContext();
    ~RestoreContext() { eglMakeCurrent(display,draw,read,context); }
};

extern "C" vr::App* quest_create(JNIEnv* env, jobject activity, jobject assets, const char* filesDir)
{
    RestoreContext restore;
    try
    {
        JavaVM* vm=nullptr;
        env->GetJavaVM(&vm);
        auto app=std::make_unique<vr::App>(filesDir);
        app->initialize(vm,activity,AAssetManager_fromJava(env,assets));
        return app.release();
    }
    catch (const std::exception& e) { LOG("%s",e.what()); return nullptr; }
}

extern "C" int quest_refresh_rates(vr::App* app, uint32_t capacity, float* rates)
{
    return app->refreshRates(capacity,rates);
}

extern "C" int quest_set_refresh_rate(vr::App* app, float hz)
{
    return app->setRefreshRate(hz) ? 1 : 0;
}

extern "C" int64_t quest_frame(vr::App* app, GLuint texture, float aspect, int score, int combo, int menu,
    vr::View view, const vr::LaneNote* notes, int count, int good, int ok, int miss, int balloon)
{
    RestoreContext restore;
    glFinish();
    try { return app->presentGame(texture,aspect,score,combo,menu,{view,notes,count,good,ok,miss,balloon}); }
    catch (const std::exception& e) { LOG("%s",e.what()); return -1; }
}

extern "C" int quest_install_frame(vr::App* app, vr::InstallPhase phase, int percent)
{
    RestoreContext restore;
    try { return static_cast<int>(app->present(0,0,phase,percent)); }
    catch (const std::exception& e) { LOG("%s",e.what()); return -1; }
}

extern "C" void quest_destroy(vr::App* app)
{
    RestoreContext restore;
    delete app;
}
