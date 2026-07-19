import { TestBed } from '@angular/core/testing';
import { AppComponent } from './app.component';

describe('AppComponent', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AppComponent],
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(AppComponent);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it(`should have the 'flight-status-ui' title`, () => {
    const fixture = TestBed.createComponent(AppComponent);
    const app = fixture.componentInstance;
    expect(app.title).toEqual('flight-status-ui');
  });

  it('should render title', () => {
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('h1')?.textContent).toContain('SkyRoute Flight Status');
  });

  it('should set result when API returns success', async () => {
    spyOn(window, 'fetch').and.returnValue(Promise.resolve({
      ok: true,
      json: () => Promise.resolve({
        flightNumber: 'BA123',
        date: '2026-07-14',
        status: 'OnTime',
        statusMessage: 'Flight is operating within 15 minutes of schedule.',
        provider: 'QuickFlight'
      })
    } as unknown as Response));

    const fixture = TestBed.createComponent(AppComponent);
    const app = fixture.componentInstance;

    await app.search();

    expect(app.result).toEqual(jasmine.objectContaining({
      flightNumber: 'BA123',
      status: 'OnTime',
      provider: 'QuickFlight'
    }));
    expect(app.errorMessage).toBe('');
  });

  it('should show an error message when API returns a failure response', async () => {
    spyOn(window, 'fetch').and.returnValue(Promise.resolve({
      ok: false,
      json: () => Promise.resolve({ message: 'Invalid request.' })
    } as unknown as Response));

    const fixture = TestBed.createComponent(AppComponent);
    const app = fixture.componentInstance;

    await app.search();

    expect(app.result).toBeNull();
    expect(app.errorMessage).toBe('Invalid request.');
  });

  it('should show a network error message when fetch throws', async () => {
    spyOn(window, 'fetch').and.returnValue(Promise.reject(new Error('Network error')));

    const fixture = TestBed.createComponent(AppComponent);
    const app = fixture.componentInstance;

    await app.search();

    expect(app.result).toBeNull();
    expect(app.errorMessage).toBe('Unable to reach the flight status API.');
  });
});
