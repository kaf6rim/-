using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Fogvale
{
    // A test owns its temporary input devices. The frame policy belongs to each
    // probe: a tour advances time, a rules check advances explicitly, and a
    // comparison must leave both the simulation clock and camera unchanged.
    internal sealed class WindowInput : IDisposable
    {
        readonly Keyboard keyboard;
        readonly Mouse mouse;
        readonly InputSettings.BackgroundBehavior previousBackground;
        readonly InputSettings.UpdateMode previousMode;
        readonly StrategyInput input;

        internal WindowInput(StrategyInput input,string keys,string pointer){
            this.input=input;
            previousBackground=InputSystem.settings.backgroundBehavior;
            previousMode=InputSystem.settings.updateMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
            keyboard=InputSystem.AddDevice<Keyboard>(keys);
            mouse=InputSystem.AddDevice<Mouse>(pointer);
        }

        internal void Send(Key key,Vector2 position,int buttons,float wheel=0){
            InputSystem.Update();
            InputState.Change(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
            InputState.Change(mouse,new MouseState{position=position,buttons=(ushort)buttons,scroll=Vector2.up*wheel});
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
        }

        internal void Compare()=>input.CompareKey(keyboard);
        internal void Dispatch()=>input.ReadStrategy(keyboard,mouse,1f/60);

        public void Dispose(){
            if(mouse.added)InputSystem.RemoveDevice(mouse);
            if(keyboard.added)InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.updateMode=previousMode;
            InputSystem.settings.backgroundBehavior=previousBackground;
        }
    }
}
