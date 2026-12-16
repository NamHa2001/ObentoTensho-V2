import { Pipe, PipeTransform } from '@angular/core';

import { formatVnd } from '../core/locale';

@Pipe({ name: 'vnd' })
export class VndPipe implements PipeTransform {
  transform(value: number): string {
    return formatVnd(value);
  }
}
