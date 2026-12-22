The TypeScript configuration of a CKomposable application and the attributes that drive the TypeScript generation (the
engine is CK.TypeScript.Engine).

The "TypeScript" client feature (`TypeScriptClientFeature`, its model `TypeScriptClientConfiguration`) makes a client of a
party a TypeScript target of its App. The TypeScript packages are `TypeScriptPackage`,
`TypeScriptGroup`, `[TypeScriptPackage]`, `[TypeScriptFile]`, `[TypeScriptImportLibrary]`, `[RegisterTypeScriptType<T>]`,
`[AppStyleImport]`, `[YarnPackageExtension]` and `[PackageResolution]`; `[TypeScriptType]` configures a type. A client has at most one framework
(`ITypeScriptFramework`).

See the [README](https://github.com/signature-opensource/CK-TypeScript/blob/stable/CK.TypeScript/README.md).
