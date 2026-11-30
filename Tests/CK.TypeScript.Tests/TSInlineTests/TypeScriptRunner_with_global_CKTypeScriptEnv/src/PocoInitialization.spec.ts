import { WithReadOnly } from "@local/ck-gen";
import { WithDefaults } from "@local/ck-gen";

describe('created poco are initialized', () => {
  it('with readonly', () => {
    const p = new WithReadOnly();
    expect( p.list ).toBeDefined();
    expect( p.map).toBeDefined();
    expect( p.set ).toBeDefined();
    expect( p.targetPath ).toBeDefined();
    expect( p.poco ).toBeDefined();
    // ... and this should be initialized!
    expect( p.poco.nullableInt ).toBeUndefined();
    expect( p.poco.intNoDefault ).toBe( 0 );
    expect( p.poco.intWithDefault ).toBe( 3712 );
    expect( p.poco.nullableIntWithDefault ).toBe( 42 );
  });
  it('with defaults', () => {
    const p = new WithDefaults();
    expect( p.nullableInt ).toBeUndefined();
    expect( p.intNoDefault ).toBe( 0 );
    expect( p.intWithDefault ).toBe( 3712 );
    expect( p.nullableIntWithDefault ).toBe( 42 );
  });
});
