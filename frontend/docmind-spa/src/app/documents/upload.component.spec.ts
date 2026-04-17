import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { UploadComponent } from './upload.component';

describe('UploadComponent.validate', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [UploadComponent],
      providers: [provideRouter([]), provideHttpClient()],
    }).compileComponents();
  });

  function makeFile(name: string, size: number, type: string): File {
    const blob = new Blob([new Uint8Array(size)], { type });
    return new File([blob], name, { type });
  }

  it('accepts a valid pdf within size limit', () => {
    const fixture = TestBed.createComponent(UploadComponent);
    const component = fixture.componentInstance;

    const result = component.validate(makeFile('doc.pdf', 1024, 'application/pdf'));

    expect(result).toBeNull();
  });

  it('rejects non-pdf content type', () => {
    const fixture = TestBed.createComponent(UploadComponent);
    const component = fixture.componentInstance;

    const result = component.validate(makeFile('doc.png', 100, 'image/png'));

    expect(result).toContain('PDF');
  });

  it('rejects files above 50MB', () => {
    const fixture = TestBed.createComponent(UploadComponent);
    const component = fixture.componentInstance;
    const bigSize = 51 * 1024 * 1024;

    const result = component.validate(makeFile('big.pdf', bigSize, 'application/pdf'));

    expect(result).toContain('50MB');
  });

  it('rejects empty files', () => {
    const fixture = TestBed.createComponent(UploadComponent);
    const component = fixture.componentInstance;

    const result = component.validate(makeFile('empty.pdf', 0, 'application/pdf'));

    expect(result).toContain('vazio');
  });
});
