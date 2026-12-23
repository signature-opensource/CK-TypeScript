# CK.TypeScript.Engine

The TypeScript engine. When a CKomposable application is built, it generates for each TypeScript client of a party the
`ck-gen/` folder of the target TypeScript project: the TypeScript projection of the C# types (the Poco types among them) and
the resources of the TypeScript packages, transformed by their transformers. It then integrates this code in the target
project: its `package.json` and `tsconfig.json`, and Yarn.

The configuration, the packages and the attributes that drive it are in [CK.TypeScript](../CK.TypeScript/README.md);
the model of the generated code is [CK.TypeScript.CodeGen](../CK.TypeScript.CodeGen/README.md).

## The engine

The engine of the TypeScript clients, [`TypeScriptClientsAttributeImpl`](TypeScriptClientsAttributeImpl.cs) (the
`[TypeScriptClients]` of `TypeScriptClientFeatureDriver`, the driver of the "TypeScript" client feature), is made of
engine handlers (CK.Engine.ReaDI). In each App:

- `ReadTargets` reads the clients of the root party of the App that have the "TypeScript" client feature (the
  `PartyConfigurationCheck` of CK.AppIdentity.Engine, `PartyClientAppBuilderContributor.TryReadClients`): each one is a
  [`TypeScriptTargetConfiguration`](TypeScriptTargetConfiguration.cs) of the `TypeScriptTargets` builder. The engine of
  a TypeScript framework completes them: `TypeScriptTargets.SetClientApplication` makes a client a client application
  (its request path and its `DevServerPort`). The options of a client feature are keys of its section: an engine that
  reads the section reserves them (`PartyConfigurationCheck.GetOptionNames`), like "NgApp" and its "DesktopNgApp".
- `CheckTargets` checks the closed targets (see the rules in
  [CK.TypeScript](../CK.TypeScript/README.md#the-typescript-clients)): a target project per client, a valid name, the
  `DevServerPort` of a client application, unique request paths and `DevServerPort`, at most one default client
  application. Its `TypeScriptClients` holds the targets: the [`TypeScriptGenContext`](TypeScriptGenContext.cs)
  scopes, whose types are the members of the type set of their client.
- `SelectPackages` selects the packages of each target (the `TypeScriptPackageSelection`, see
  [CK.TypeScript](../CK.TypeScript/README.md#selecting-the-packages-of-a-client)). The TypeScript space of the App (its
  TypeScript packages and groups and the abstractions they implement, `TypeScriptPackageSelection.Target.Space`) is the
  compatibility rule of the selection and of the resource space of each target: a relation to another resource group is
  ignored. Outside a run (the configurator's plugins), `TypeScriptInitializer.SelectClientPackages` computes the
  selection of one client the same way, from the types of the App and the client's type set.
- `BurnClients` burns, in the generated code of the App (the `CompiledConfigurationBuilder` of CK.Engine), what the build
  computes for each client: its `ProjectPath` and its `Facts` (the union of the `[PartyClientFact]` of its selected
  TypeScript packages). It also writes the `"$StObjGen/Clients.props"` of the host: the client applications that its
  publication builds.

Then each target runs its stages, each one a product of the target:

| Action | Product |
|---|---|
| `StartCode` | The [`TypeScriptInitializer`](TypeScriptInitializer.cs) (a builder): the registered types (the `[TypeScriptType]` and `ITSCodeGeneratorType` of the App's types (a Poco type travels by the frontier of the client, not by its type set), the `[RegisterTypeScriptType]` of the selected packages), the packages and the global generators, that the engine handlers that take the initializer add (`TypeScriptInitializer.AddGlobalGenerator`); one of them can restrict the Poco types of the target (`TypeScriptInitializer.RestrictPocoTypes`: the Cris frontier of the client). |
| `CreateContext` | The `TypeScriptContext`, from the closed initializer: its set of Poco types (see [CK.TypeScript](../CK.TypeScript/README.md#the-poco-types-of-a-client)) and, when CK.Poco.Exc.Json is in the App, their JSON names. No run time filter is registered (the engine of a restriction registers its own one). The code starts: Yarn, the standard types, `ITSCodeGenerator.StartCodeGeneration`. |
| `StartSpace` | The `ResSpaceConfiguration` (a builder): the resource space. The selected packages register themselves in it (see [below](#typescript-packages-and-their-resources)), the unselected ones are registered as optional packages. |
| `Sort` | The `ResSpaceData`: the registered types are resolved and the packages sorted. |
| `OpenCode` | The `TypeScriptRoot` (a builder, `TypeScriptContext.Root`): the code to which the engine handlers of the target contribute; the packages and their extensions generate their code, in the order of the resource space. |
| `Publish` | The `TypeScriptCode`: the generated code, once the `TypeScriptRoot` is closed. |
| `StartInstall` | The `ResSpaceBuilder` (a builder): the install handlers. |
| `Install` | The resources are installed in `{TargetProjectPath}/ck-gen`. The application's own resources are in `{TargetProjectPath}/ck-gen-app`. |

The files are saved at the end of the run (`Ending<GenContext>`).

## The TypeScript clients declared by the parties ("ckonf.jsonc")

When a "XXX.Builder" project has a `ckonf.jsonc` (see CK.AppBuilder), the
[`TypeScriptAppBuilderContributor`](TypeScriptAppBuilderContributor.cs) handles the clients that the parties declare with
the "TypeScript" client feature (it requires the `PartyClientAppBuilderContributor` of CK.AppIdentity.PartyClient.Engine):

- the App builder reads the Compile view of its model
  ([`TypeScriptClientConfiguration`](../CK.TypeScript/Configuration/TypeScriptClientConfiguration.cs)). An unknown key is
  an error, and so is a value that the engine writes (`ProjectPath`, `Facts`);
- the `Types` and `ExcludedTypes` of the client are its type set (type names);
- the client is handled (`DeclaredClient.SetHandled( "TypeScript" )`): a client has one build feature;
- the values of the model are burnt: they are not projected in the host's `appsettings.json`, the feature stays
  declared (written `true` when it is emptied, `AppConfiguration.AddDeclarationKey`).

The engine reads the clients from the configuration of the App (`TypeScriptAppBuilderContributor.HasTypeScript` says
whether a declared client has the feature).

```jsonc
"PartyClient": {
  "App":     { "TypeScript": true, "NgApp": { "RequestPath": "/", "DevServerPort": 4200 }, "Hosting": true },
  "MiniApp": { "Types": [ "CK.Ng.Cris.AspNet.CrisAspNetPackage, CK.Ng.Cris.AspNet" ],
               "TypeScript": { "ActiveCultures": [ "en", "fr" ] },
               "NgApp": { "DevServerPort": 4201 },
               "Hosting": true }
}
```

## The TypeScript context

A [`TypeScriptContext`](TypeScriptContext.cs) runs the generation of one client. It exposes the `Target`
(`TypeScriptGenContext`), its `Configuration`, the `Root` (`TypeScriptRoot`), the `PocoCodeGenerator`, the
`ActiveCultures`, the `GlobalGenerators`, the `IntegrationContext` (null when the `IntegrationMode` is `None`) and the
`BeforeCodeGeneration`, `AfterDeferredCodeGeneration` and `AfterCodeGeneration` events (relayed from the
`TypeScriptRoot` with the context as sender).

## Code generators

| Extension point | Role |
|---|---|
| [`ITSCodeGenerator`](ITSCodeGenerator.cs) | A global generator: `StartCodeGeneration` is called once the context is set up (to generate code and subscribe to events), `OnResolveType` and `OnResolveObjectKey` for each type or key to resolve. An engine handler that takes the `TypeScriptInitializer` of the target adds it (`AddGlobalGenerator`), and can register the C# types that need a TypeScript projection (`EnsureRegister`). |
| [`ITSCodeGeneratorType`](ITSCodeGeneratorType.cs) | A generator bound to the type it decorates, implemented by the engine implementation of an attribute of the type (read from the type cache for the types of the App): `ConfigureBuilder` configures the `RequireTSFromTypeEventArgs` of the type. It must be stateless (it is called once per context). It can specialize `TypeScriptTypeAttributeImpl`. |
| [`ITSPocoCodeGenerator`](ITSPocoCodeGenerator.cs) | The generator of the Poco types (`TypeScriptContext.PocoCodeGenerator`): its `TypeScriptSet`, its `CTSTypeSystem` when Json serialization is available, and the `AbstractPocoGenerating`, `NamedRecordPocoGenerating` and `PrimaryPocoGenerating` events to extend the generated code. |

To resolve a C# type, the context applies its configuration (its `[TypeScriptType]` or the configured one), then calls
the global generators and the generators bound to the type.

The engine handler of `[TypeScriptImportLibrary]` ([`TypeScriptImportLibraryAttributeImpl`](AttributesImpl/TypeScriptImportLibraryAttributeImpl.cs))
is such a global generator: it registers its library, except when its type is a package that the target doesn't
select.

## TypeScript packages and their resources

[`TypeScriptGroupOrPackageAttributeImpl`](AttributesImpl/TypeScriptGroupOrPackageAttributeImpl.cs) implements
`[TypeScriptPackage]` and `[TypeScriptGroup]` (their common interface is `ITypeScriptGroupOrPackageAttribute`), and is
the base class of the implementations of their specializations. It is the engine handler of its package, called in each
target whose client's type set contains the package:

- `RegisterPackage` registers a selected package in the resource space of the target (`ResSpaceConfiguration`), then
  calls the `OnCreateResPackageDescriptor` hook. `HasResPackage` false means no package in the resource space.
- `GenerateCode` is called once the space is sorted, in its order (it takes the `ResPackage` of the package and
  contributes to the `TypeScriptRoot`): it moves a manual `index.ts` barrel to the generated code, in the
  `OnResPackageAvailable` hook. Nothing is done for a package outside the space.

Its constructor takes nothing: a specialization checks the decorated type in `OnInitialized` (an error fails the
build). `[ReaDI]` is not inherited: the class of a specialization carries it, or the build fails.

The other attributes of a package are `ChildEngineAttribute<ITypeScriptGroupOrPackageAttribute>`: they are declared after
the package's attribute (else the type cache reports that their parent is missing). Their implementations derive from
[`TypeScriptGroupOrPackageAttributeImplExtension<TAttr>`](AttributesImpl/TypeScriptGroupOrPackageAttributeImplExtension{TAttr}.cs),
whose engine handler calls the `OnResPackageAvailable` hook after the package's: they also carry `[ReaDI]`. This is
[`AppStyleImportAttributeImpl`](AttributesImpl/AppStyleImportAttributeImpl.cs):

```csharp
[ReaDI]
public partial class AppStyleImportAttributeImpl : TypeScriptGroupOrPackageAttributeImplExtension<AppStyleImportAttribute>
{
    /// <inheritdoc/>
    protected override bool OnResPackageAvailable( IActivityMonitor monitor,
                                                   TypeScriptContext context,
                                                   TypeScriptGroupOrPackageAttributeImpl tsPackage,
                                                   ResSpaceData spaceData,
                                                   ResPackage package )
    {
        context.AddAppStyle( Attribute.AfterContent
                                ? package.AfterResources.Index
                                : package.Resources.Index,
                             Attribute.ImportPath );
        return true;
    }
}
```

The other extensions are [`TypeScriptFileAttributeImpl`](AttributesImpl/TypeScriptFileAttributeImpl.cs),
[`YarnPackageExtensionAttributeImpl`](AttributesImpl/YarnPackageExtensionAttributeImpl.cs) and
[`PackageResolutionAttributeImpl`](AttributesImpl/PackageResolutionAttributeImpl.cs) (the invalid declarations are
generation errors that name the decorated type).

The resource space installs in `ck-gen/`:

- the assets (in `ts-assets`) and the locales (in `ts-locales`) of the packages;
- the `.ts`, `.html` and `.less` files, transformed by their transformers (see
  [CK.ResourceSpace.Transformable](../CK.ResourceSpace.Transformable/README.md)), with the TypeScript, Html and Less
  languages of [CK-Transform](https://github.com/signature-opensource/CK-Transform). The install hooks of the context:
  - lift the `variables.less` (or `{folder}.variables.less`) of the packages in `ck-gen/styles/variables.less`;
  - write `ck-gen/styles/styles.less`, that imports the primary `.less` file of each package (`styles.less` or a name
    that starts with the package's folder name), and ensure that the application's `src/styles.less` imports it and the
    `[AppStyleImport]` stylesheets;
  - rewrite the named imports from `'@local/ck-gen'` of a resource `.ts` file to the file that declares each type.

A transformer whose target starts with `../` transforms a file of the target project: it must be in its `src/` folder.

### The generated `locales.ts`

Next to the translation files of the active cultures, `ck-gen/ts-locales/locales.ts` exports `loadTranslations`, the
`LocaleInfo` type, `CKLocales`, the `locales` of the active cultures and `DEFAULT_LOCALE_INFO`. A package adds its
feature to it (a framework's locale data, a translation library, a component library's cultures) with a
[`TSLocalesContributor`](TSLocalesContributor.cs) registered by `TypeScriptContext.AddLocalesContributor`, typically
from the `OnResPackageAvailable` of one of its attribute implementations (an engine registers its own without
package, from `ITSCodeGenerator.StartCodeGeneration`: it comes first). A contributor adds import lines, a prelude
written after the imports, fields of `LocaleInfo` (`TSLocaleInfoField`: a name, a TypeScript type and the value of each
culture) and an epilogue written after `DEFAULT_LOCALE_INFO`; the contributions are written in the order of their
packages (the contributions of an engine first).

## Integration in the target project

When the `IntegrationMode` is `Inline` (the default), the [`TypeScriptIntegrationContext`](TypeScriptIntegrationContext.cs):

- maps `@local/ck-gen` and `@local/ck-gen/*` to the `ck-gen/` folder in the `compilerOptions.paths` of `tsconfig.json`
  (a default `tsconfig.json` is created when there is none);
- updates the dependencies of `package.json` with the libraries of the generated code, and settles the TypeScript
  version, the first one of: the configured library version, the target project's, the one declared by the code, the
  Yarn TypeScript sdk's, the configuration's `DefaultTypeScriptVersion`, `TypeScriptIntegrationContext.DefaultTypeScriptVersion`;
- writes the Yarn settings declared by the packages, merged in their topological order by
  [`YarnSettings`](YarnSettings.cs): the `[PackageResolution]` in the `resolutions` of `package.json` (the declared value
  replaces the entry's, the other entries are kept) and the `[YarnPackageExtension]` in the `packageExtensions` setting of
  the application's `.yarnrc.yml`, each entry preceded by a comment naming its declaring type and its reason. The engine
  owns this setting only: the other settings of the file (Yarn writes some when it migrates an older lockfile) are kept,
  and the file is deleted when nothing else remains;
- runs the Yarn install when needed: Yarn never detects a change of its configuration, so after a successful install
  the engine writes `.yarn/ck-install-state`, the hash of the `package.json` and `.yarnrc.yml` texts, and installs again
  when they don't match it (the marker is deleted before an install: a failed one leaves none). The marker describes
  the local install: the yarn root's `.gitignore` ignores it (`**/.yarn/ck-install-state`);
- after an install, warns when a package of the application's runtime graph (reached from its `dependencies`, at any
  depth) is installed as more than one instance by Yarn Plug'n'Play: a library doesn't declare a peer, and the
  application runs two copies of the package. The warning names the instances and the packages that use them; the fix
  is a `[YarnPackageExtension]`. [`YarnPnpDuplicatedInstances`](YarnPnpDuplicatedInstances.cs) explains its design
  (its cost, why the runtime graph only, why a warning);
- raises `OnBeforeIntegration` (its arguments can add dependencies and run the Yarn install) and `OnAfterIntegration`;
  both can replace the `JestSetup` handler;
- with `AutoInstallJest`, adds Jest to the dev dependencies and a `"test": "jest"` script, and its `JestSetupHandler`
  writes `jest.config.js`, `jest-setup.ts` and a sample `.spec.ts` in `src/` when there is none.

It also adds the `ck-watch` script to `package.json`: `yarn ck-watch` runs the
[CK.TypeScript.LiveEngine](../CK.TypeScript.LiveEngine/README.md) from the target project. The `package.json` is
usually committed, so the script doesn't depend on the build configuration: its configuration folder is the
`BUILD_CONFIGURATION` environment variable, `Debug` by default (Yarn expands it on every OS):

```json
"ck-watch": "dotnet \"$PROJECT_CWD/../../bin/${BUILD_CONFIGURATION:-Debug}/net10.0/CK.TypeScript.LiveEngine.dll\""
```

Set `BUILD_CONFIGURATION=Release` to run the LiveEngine of a Release build. For the same reason, the engine writes
`package.json` only when its content changes, and ends it with a newline like Yarn does.

`TypeScriptIntegrationContext.RunYarn`, `TypeScriptIntegrationContext.RunYarnProcess` and
`TypeScriptIntegrationContext.RunProcess` run commands in the target project.

## Yarn

The engine embeds Yarn `4.18.1` (`YarnHelper.AutomaticYarnVersion`) and looks for a Yarn in the target project or above.
The `InstallYarn` option of the configuration decides what happens:

| `YarnInstallOption` | Behavior |
|---|---|
| `AutoUpgrade` (default) | Installs the embedded Yarn when none is found, and upgrades a lower version. |
| `AutoInstall` | Installs the embedded Yarn when none is found. |
| `None` | Never installs Yarn. |

A Yarn is installed at the root of the git working tree (shared by its projects), or in the target project when there is
no `.git` above. The `packageManager` of `package.json` is set to its version. When the Yarn TypeScript sdk doesn't match
the selected TypeScript version, `@yarnpkg/sdks` is added and `yarn sdks vscode` is run. The installs of parallel
processes are serialized by a machine-wide lock on the Yarn root (`TypeScriptIntegrationContext.AcquireYarnRootLock`).

## Requires.

- [CK.TypeScript](../CK.TypeScript/README.md) for the configuration and the attributes.
- [CK.TypeScript.CodeGen](../CK.TypeScript.CodeGen/README.md) for the model of the generated code.
- [CK.TypeScript.LiveEngine](../CK.TypeScript.LiveEngine/README.md): not used by the engine, it is referenced to compute
  the path of the `ck-watch` script.
- [CK.Html.Transform](https://github.com/signature-opensource/CK-Transform/blob/stable/CK.Html.Transform/README.md),
  [CK.Less.Transform](https://github.com/signature-opensource/CK-Transform/blob/stable/CK.Less.Transform/README.md) and
  [CK.TypeScript.Transform](https://github.com/signature-opensource/CK-Transform/blob/stable/CK.TypeScript.Transform/README.md)
  for the transformer languages.
- CK.Poco.Exc.Json.Engine for the Poco types and their Json serialization.
- [CK.AppIdentity.PartyClient.Engine](https://github.com/signature-opensource/CK-AppIdentity/blob/stable/CK.AppIdentity.PartyClient.Engine/README.md)
  for the clients declared by the parties (and CK.AppIdentity.Engine for the check of the party).
