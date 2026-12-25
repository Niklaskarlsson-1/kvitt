import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach, vi } from 'vitest';

afterEach(cleanup);
// jsdom saknar matchMedia.
window.matchMedia = vi.fn().mockReturnValue({ matches: false });
