import { ICommandAbs } from './ICommandAbs';
import { ICommand } from '../../CK/Cris/Model';

/**
 * Specializes the ICommandAbs to return an object.
 **/
export interface ICommandAbsWithResult extends ICommandAbs, ICommand<{}> {
readonly _brand: ICommandAbs["_brand"] & ICommand<{}>["_brand"] & {"26":any};
}
