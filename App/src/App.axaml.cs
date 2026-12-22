namespace Markwardt.SteamCurator;

/// <summary>The Avalonia application, which composes the object graph.</summary>
internal sealed partial class App : Application
{
    /// <inheritdoc />
    public override void Initialize()
        => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // LocalApplicationData does not roam: a session belongs to the machine it was made on.
            string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
            SteamLibrary library = new();
            HttpClient web = CreateClient(new SocketsHttpHandler());

            // The signed in client sends only the cookie it is given, and never carries it on to wherever a redirect points.
            HttpClient signedIn = CreateClient(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false });
            string folder = Path.Combine(data, "SteamCurator");
            SteamStore store = new(web);
            PictureDecoder decoder = new();
            AccountDatabases databases = new(folder);
            DescriptorService descriptors = CreateDescriptors(folder, databases, store);
            EarlierFiles earlier = new(folder);
            LibraryViewModel lists = new(
                library,
                store,
                new SteamAccount(signedIn),
                new ImageLoader(web, decoder),
                new AppraisalStore(databases, earlier),
                new Recommender(store, new SimilarCache(databases), Random.Shared),
                new LibraryCache(databases, earlier),
                new VideoPlayer(),
                new ViewStore(databases, earlier),
                new CustomTagStore(databases, earlier),
                new TrackedStore(databases),
                new DismissalStore(databases),
                new PreferenceStore(databases),
                new SteamInstall(),
                new SteamLinks(new UriOpener()),
                databases,
                new CardCache(databases),
                new ImageLoader(web, decoder, new PictureCache(databases)),
                descriptors,
                TimeSpan.FromMilliseconds(600),
                TimeSpan.FromSeconds(5));
            MainViewModel viewModel = new(library, new SteamGuardPrompt(new UiDispatcher()), new SessionStore(folder), lists);
            desktop.MainWindow = new MainWindow { DataContext = viewModel, WindowState = WindowState.Maximized };
            desktop.ShutdownRequested += (_, _) => viewModel.CancelCommand.Execute(null);

            desktop.Exit += (_, _) =>
            {
                // Stops any playing video while there is still a program to stop it.
                lists.CloseDetailsCommand.Execute(null);

                // Folds the write ahead log into the database.
                databases.Close();
            };

            // Posted, so that the automatic sign in starts once the dispatcher is running.
            Dispatcher.UIThread.Post(() => viewModel.ResumeCommand.Execute(null));
        }

        base.OnFrameworkInitializationCompleted();
    }

    private DescriptorService CreateDescriptors(string folder, IAccountDatabases databases, ISteamStore store)
    {
        // Describing only ever runs on the user's own subscription: the AI tools would bill an API key instead if they saw one.
        foreach (string name in new[] { "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "OPENAI_API_KEY", "CODEX_API_KEY" })
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        string ai = Path.Combine(folder, "ai");

        // One folder for every request, as the AI tools keep something of each folder they are run in.
        string workspace = Path.Combine(ai, "workspace");
        Directory.CreateDirectory(workspace);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(ai, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        DescriptorStore kept = new(databases);
        return new(kept, new DossierReader(store, kept, TimeProvider.System), new DescriberAi(new Prompter(ai), workspace), TimeProvider.System);
    }

    private HttpClient CreateClient(SocketsHttpHandler handler)
    {
        // A connection idle for long is often dead without either end knowing, after the machine slept or a router forgot it.
        handler.PooledConnectionIdleTimeout = TimeSpan.FromMinutes(1);
        handler.PooledConnectionLifetime = TimeSpan.FromMinutes(5);
        handler.KeepAlivePingPolicy = HttpKeepAlivePingPolicy.WithActiveRequests;
        handler.KeepAlivePingDelay = TimeSpan.FromSeconds(20);
        handler.KeepAlivePingTimeout = TimeSpan.FromSeconds(10);
        HttpClient client = new(new RetryHandler(handler, 3, TimeSpan.FromSeconds(1))) { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SteamCurator");
        return client;
    }
}
