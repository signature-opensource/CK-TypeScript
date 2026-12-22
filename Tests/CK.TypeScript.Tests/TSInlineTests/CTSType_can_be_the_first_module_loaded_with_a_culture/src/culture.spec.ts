// CTSType.ts is loaded first: it imports NormalizedCultureInfo, whose code default is created by its module.
import { CTSType } from "@local/ck-gen/CK/Core/CTSType";
import { NormalizedCultureInfo, WithCulture } from "@local/ck-gen";

describe('CTSType loaded first', () => {
  it('the code default culture is tagged and serializable', () => {
    expect( NormalizedCultureInfo.codeDefault.name ).toBe( "en" );
    expect( CTSType.stringify( NormalizedCultureInfo.codeDefault ) ).toBe( '["NormalizedCultureInfo","en"]' );
    const p = new WithCulture();
    expect( p.culture ).toBe( NormalizedCultureInfo.codeDefault );
  });
});
