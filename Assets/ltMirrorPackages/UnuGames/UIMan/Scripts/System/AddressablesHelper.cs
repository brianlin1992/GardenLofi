using System;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.U2D;
using UnuGames;
// N6: Live2D removed

using UnityObject = UnityEngine.Object;
using UnityEngine.AddressableAssets.ResourceLocators;
using System.Threading.Tasks;

public static class AddressablesHelper
{
    private static bool _registered;

    public static bool Registered => _registered;
    public static bool HasInit = false;


    [RuntimeInitializeOnLoadMethod]
    static void ResetStatic()
    {
        _registered = false;
        HasInit = false;
    }
    public static void RegisterLoaders()
    {
        if (_registered)
            return;

        UnuGames.UIManLoader.Initialize(new UIManLoader());
        UnuGames.SpriteAtlasManager.Silent = true;
        UnityEngine.U2D.SpriteAtlasManager.atlasRequested += LoadSpriteAtlas;

        _registered = true;
    }

    public static async void Initialize(Action onComplete, Action onFailed = null)
    {
        if(HasInit)
        {
            Debug.Log("AddressablesManager has been init");
            onComplete.Invoke();
            return;
        }
        HasInit = true;
        Debug.Log("Initialize...");
        System.Diagnostics.Stopwatch stopwatch = new System.Diagnostics.Stopwatch();
        stopwatch.Start();
        Task<OperationResult<IResourceLocator>> task = AddressablesManager.InitializeAsync();
        Debug.Log("start task...");
        await Task.WhenAll(task);
        stopwatch.Stop();
        await Task.Delay(10);
        Debug.Log($"done task... {stopwatch.Elapsed.TotalMilliseconds} ms");
        onComplete.Invoke();
    }
    
    private readonly struct UIManLoader : IUIManLoader
    {
        void IUIManLoader.LoadGameObject(string key, Action<string, UnityObject> onLoaded)
        {
            AddressablesManager.LoadAsset<GameObject>(key, onLoaded);
        }

        void IUIManLoader.LoadSprite(string key, Action<string, UnityObject> onLoaded)
        {
            AddressablesManager.LoadAsset<Sprite>(key, onLoaded);
        }

        void IUIManLoader.LoadTexture2D(string key, Action<string, UnityObject> onLoaded)
        {
            AddressablesManager.LoadAsset<Texture2D>(key, onLoaded);
        }

        void IUIManLoader.LoadSpriteAtlas(string key, Action<string, UnityObject> onLoaded)
        {
            AddressablesManager.LoadAsset<SpriteAtlas>(key, onLoaded);
        }

        void IUIManLoader.LoadObject(string key, Action<string, UnityObject> onLoaded)
        {
            AddressablesManager.LoadAsset(key, onLoaded);
        }
    }

    private static void LoadSpriteAtlas(string key, Action<SpriteAtlas> onSucceeded)
    {
        AddressablesManager.LoadAsset<SpriteAtlas>(key, (_, atlas) => onSucceeded?.Invoke(atlas));
    }
}

