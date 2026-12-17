The TypeScript engine of a CKomposable application: generates the `ck-gen/` folder of each TypeScript target project
and integrates it in the project.

Its engine handlers ([`TypeScriptClientsAttributeImpl`](https://github.com/signature-opensource/CK-TypeScript/blob/stable/CK.TypeScript.Engine/TypeScriptClientsAttributeImpl.cs))
generate, for each TypeScript client of a party, the `ck-gen/` folder of the target project (the TypeScript projection of
the C# and Poco types, the resources of the TypeScript packages with their transformers) and integrates it in the project
(`package.json`, `tsconfig.json` paths for `@local/ck-gen`, Yarn, Jest). Extension points: `ITSCodeGenerator` (a global
generator, added to the `TypeScriptInitializer` by an engine handler), `ITSCodeGeneratorType`, the specializations of
`TypeScriptGroupOrPackageAttributeImpl` and the extensions of a package (`TypeScriptGroupOrPackageAttributeImplExtension<TAttr>`),
the `ITSPocoCodeGenerator` events, the `TypeScriptContext` and the `TypeScriptIntegrationContext` events.

See the [README](https://github.com/signature-opensource/CK-TypeScript/blob/stable/CK.TypeScript.Engine/README.md).
